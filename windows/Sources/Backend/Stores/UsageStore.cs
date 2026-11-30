using System.Text.Json;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Manages atomic usage telemetry persistence, legacy pricing recalibration, and summary aggregation.</summary>
public sealed class UsageStore : IDisposable
{
    /// <summary>Maximum number of usage telemetry events retained on disk.</summary>
    // macOS: AppState.recordUsageEvent cap (1000)
    public const int MaxUsageEvents = 1000;

    private readonly IStoragePaths _paths;
    private readonly TimeProvider _timeProvider;
    private readonly IoGate _ioGate = new();
    private bool _disposed;

    /// <summary>Initializes a usage store with injected storage paths and clock.</summary>
    public UsageStore(IStoragePaths paths, TimeProvider timeProvider)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Loads usage events from disk, recalibrating legacy zero-token or under-estimated records or seeding showcase data.</summary>
    // macOS: UsageStore.loadUsageHistory
    public async Task<UsageLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            (List<UsageEvent>? decoded, _, _) = await AtomicFile.ReadJsonAsync(
                _paths.UsageFilePath,
                SvaramJsonContext.Default.ListUsageEvent,
                _timeProvider,
                cancellationToken).ConfigureAwait(false);

            if (decoded is not null)
            {
                bool migrated = false;
                List<UsageEvent> recalibrated = new(decoded.Count);
                for (int i = 0; i < decoded.Count; i++)
                {
                    UsageEvent item = decoded[i];
                    bool needsFix = (item.OutputTokens == 0 && (item.WordCount > 0 || item.AudioDurationSeconds > 0))
                        || (item.AudioDurationSeconds >= 30 && item.EstimatedCostUsd < 0.0005);

                    if (!needsFix)
                    {
                        recalibrated.Add(item);
                        continue;
                    }

                    migrated = true;
                    int effectiveWords = Math.Max(
                        1,
                        item.WordCount > 0
                            ? item.WordCount
                            : (int)Math.Round(item.AudioDurationSeconds * 2.3, MidpointRounding.AwayFromZero));
                    int fixedOutTokens = item.OutputTokens > 0
                        ? item.OutputTokens
                        : Math.Max(1, (int)Math.Round(effectiveWords * 1.3, MidpointRounding.AwayFromZero));
                    int fixedInTokens = item.InputTokens > 0 ? item.InputTokens : 120;
                    double newCost = GeminiPricingEstimator.CalculateCost(
                        audioDurationSeconds: item.AudioDurationSeconds,
                        inputTokens: fixedInTokens,
                        outputTokens: fixedOutTokens);

                    recalibrated.Add(new UsageEvent(
                        id: item.Id,
                        timestamp: item.Timestamp,
                        audioDurationSeconds: item.AudioDurationSeconds,
                        inputTokens: fixedInTokens,
                        outputTokens: fixedOutTokens,
                        wordCount: effectiveWords,
                        isPolished: item.IsPolished,
                        modelStt: GeminiModelInfo.TranscriptionModelId,
                        modelRewriter: item.IsPolished ? GeminiModelInfo.RewritingModelId : null,
                        estimatedCostUsd: newCost));
                }

                return new UsageLoadResult(recalibrated.AsReadOnly(), NeedsSave: migrated);
            }

            return new UsageLoadResult(
                StarterSeedData.CreateDefaultStarterUsageEvents(_timeProvider),
                NeedsSave: true);
        }
        finally
        {
            _ioGate.Exit();
        }
    }

    /// <summary>Atomically serializes and writes usage events to disk.</summary>
    // macOS: UsageStore.save
    public async Task SaveAsync(IReadOnlyList<UsageEvent> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);

        List<UsageEvent> snapshot = [.. events];
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, SvaramJsonContext.Default.ListUsageEvent);

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            await AtomicFile.WriteBytesAsync(_paths.UsageFilePath, bytes, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Exit();
        }
    }

    /// <summary>Appends a usage event and retains at most the latest 1,000 events.</summary>
    // macOS: AppState.recordUsageEvent
    public static IReadOnlyList<UsageEvent> Append(IReadOnlyList<UsageEvent> events, UsageEvent usageEvent)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(usageEvent);

        int skip = Math.Max(0, events.Count + 1 - MaxUsageEvents);
        List<UsageEvent> updated = new(Math.Min(events.Count + 1, MaxUsageEvents));
        for (int i = skip; i < events.Count; i++)
        {
            updated.Add(events[i]);
        }

        updated.Add(usageEvent);
        return updated.AsReadOnly();
    }

    /// <summary>Aggregates audio duration, estimated tokens, words, costs, and mode counts across events.</summary>
    // macOS: UsageStore.summarize
    public static UsageSummary Summarize(IEnumerable<UsageEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        double totalSecs = 0;
        long totalTokens = 0;
        long totalWords = 0;
        long spokenWords = 0;
        double totalCost = 0;
        int polished = 0;
        int direct = 0;
        int count = 0;

        foreach (UsageEvent item in events)
        {
            count++;
            totalSecs += item.AudioDurationSeconds;
            int audioTokens = GeminiPricingEstimator.EstimateAudioTokens(item.AudioDurationSeconds);
            totalTokens += (long)audioTokens + item.InputTokens + item.OutputTokens;
            totalWords += item.WordCount;
            if (item.AudioDurationSeconds > 0)
            {
                spokenWords += item.WordCount;
            }

            totalCost += item.EstimatedCostUsd;
            if (item.IsPolished)
            {
                polished++;
            }
            else
            {
                direct++;
            }
        }

        return new UsageSummary(
            audioDurationSeconds: totalSecs,
            totalTokens: (int)Math.Clamp(totalTokens, 0, int.MaxValue),
            totalWords: (int)Math.Clamp(totalWords, 0, int.MaxValue),
            spokenWords: (int)Math.Clamp(spokenWords, 0, int.MaxValue),
            estimatedCostUsd: totalCost,
            sessionCount: count,
            polishedCount: polished,
            directCount: direct);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _ioGate.Dispose();
    }
}
