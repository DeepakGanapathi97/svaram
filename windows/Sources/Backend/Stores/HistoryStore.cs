using System.Text.Json;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Manages atomic persistence, starter seeding, retention pruning, 200-item capping, and search filtering for history.</summary>
public sealed class HistoryStore : IDisposable
{
    /// <summary>Maximum number of history records retained on disk.</summary>
    // macOS: AppState.prependHistory cap (200)
    public const int MaxHistoryItems = 200;

    private readonly IStoragePaths _paths;
    private readonly ISettingsStore _settings;
    private readonly TimeProvider _timeProvider;
    private readonly IoGate _ioGate = new();
    private bool _disposed;

    /// <summary>Initializes a history store with injected storage paths, settings, and clock.</summary>
    public HistoryStore(IStoragePaths paths, ISettingsStore settings, TimeProvider timeProvider)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Loads history from disk, filtering leaked JSON or banned items and seeding showcase items once on first run.</summary>
    // macOS: HistoryStore.loadHistory
    public async Task<HistoryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _settings.MigrateLegacyKeysIfNeeded();

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            (List<DictationRecord>? decoded, _, _) = await AtomicFile.ReadJsonAsync(
                _paths.HistoryFilePath,
                SvaramJsonContext.Default.ListDictationRecord,
                _timeProvider,
                cancellationToken).ConfigureAwait(false);

            if (decoded is not null)
            {
                _settings.SetHasSeededStarterHistory(true);
                if (decoded.Count == 0)
                {
                    return new HistoryLoadResult([], NeedsSave: false);
                }

                List<DictationRecord> valid = new(decoded.Count);
                for (int i = 0; i < decoded.Count; i++)
                {
                    DictationRecord rec = decoded[i];
                    string txt = rec.Variants.TryGetValue(rec.ActiveMode.ToRawValue(), out string? variant)
                        ? variant
                        : rec.OriginalTranscript;
                    bool isRawJson = txt.Contains("\"original_transcript\":", StringComparison.Ordinal)
                        || txt.Contains("\"formatted_text\":", StringComparison.Ordinal);
                    bool hasBlacklisted = DictionaryStore.IsBlacklistedTerm(txt)
                        || DictionaryStore.IsBlacklistedTerm(rec.OriginalTranscript);

                    if (!isRawJson && !hasBlacklisted && !string.IsNullOrWhiteSpace(txt))
                    {
                        valid.Add(rec);
                    }
                }

                return new HistoryLoadResult(valid.AsReadOnly(), NeedsSave: valid.Count != decoded.Count);
            }

            if (_settings.GetHasSeededStarterHistory())
            {
                return new HistoryLoadResult([], NeedsSave: true);
            }

            _settings.SetHasSeededStarterHistory(true);
            return new HistoryLoadResult(
                StarterSeedData.CreateDefaultStarterHistory(_timeProvider),
                NeedsSave: true);
        }
        finally
        {
            _ioGate.Exit();
        }
    }

    /// <summary>Atomically serializes and writes the history records to disk.</summary>
    // macOS: HistoryStore.save
    public async Task SaveAsync(IReadOnlyList<DictationRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ObjectDisposedException.ThrowIf(_disposed, this);

        List<DictationRecord> snapshot = [.. records];
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, SvaramJsonContext.Default.ListDictationRecord);

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            await AtomicFile.WriteBytesAsync(_paths.HistoryFilePath, bytes, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Exit();
        }
    }

    /// <summary>Prepends a record, purges expired entries against the retention cutoff, and caps at 200 items.</summary>
    // macOS: AppState.prependHistory
    public IReadOnlyList<DictationRecord> Prepend(
        IReadOnlyList<DictationRecord> records,
        DictationRecord record,
        HistoryRetentionOption retention)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(record);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        double cutoffSeconds = retention.GetMaxAgeSeconds();

        List<DictationRecord> updated = new(Math.Min(records.Count + 1, MaxHistoryItems));
        if ((now - record.Timestamp).TotalSeconds <= cutoffSeconds)
        {
            updated.Add(record);
        }

        for (int i = 0; i < records.Count && updated.Count < MaxHistoryItems; i++)
        {
            DictationRecord existing = records[i];
            if ((now - existing.Timestamp).TotalSeconds <= cutoffSeconds)
            {
                updated.Add(existing);
            }
        }

        return updated.AsReadOnly();
    }

    /// <summary>Removes records older than the retention cutoff relative to the store clock.</summary>
    // macOS: AppState.purgeExpiredHistory
    public IReadOnlyList<DictationRecord> PurgeExpired(
        IReadOnlyList<DictationRecord> records,
        HistoryRetentionOption retention,
        out bool changed)
    {
        ArgumentNullException.ThrowIfNull(records);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        double cutoffSeconds = retention.GetMaxAgeSeconds();

        List<DictationRecord> kept = new(records.Count);
        for (int i = 0; i < records.Count; i++)
        {
            DictationRecord rec = records[i];
            if ((now - rec.Timestamp).TotalSeconds <= cutoffSeconds)
            {
                kept.Add(rec);
            }
        }

        changed = kept.Count != records.Count;
        return changed ? kept.AsReadOnly() : records;
    }

    /// <summary>Filters history records case-insensitively by displayed text, original transcript, or target app name.</summary>
    // macOS: HistoryStore.filter
    public static IReadOnlyList<DictationRecord> Filter(IReadOnlyList<DictationRecord> records, string? query)
    {
        ArgumentNullException.ThrowIfNull(records);

        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return records;
        }

        List<DictationRecord> matches = [];
        for (int i = 0; i < records.Count; i++)
        {
            DictationRecord rec = records[i];
            if (rec.DisplayedText.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || rec.OriginalTranscript.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || rec.TargetAppName.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(rec);
            }
        }

        return matches.AsReadOnly();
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
