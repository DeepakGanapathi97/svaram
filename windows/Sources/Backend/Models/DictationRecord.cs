using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Represents a persisted voice dictation or text-transform history entry.</summary>
[JsonConverter(typeof(DictationRecordJsonConverter))]
public sealed record DictationRecord
{
    private static readonly IReadOnlyDictionary<string, string> EmptyVariants =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Initializes a dictation record with explicit variant and timing maps.</summary>
    public DictationRecord(
        Guid id,
        DateTimeOffset timestamp,
        double durationSeconds,
        OutputMode activeMode,
        string modelId,
        string targetAppName,
        string? actionTag,
        string targetBundleId,
        string targetAppCategory,
        string windowTitle,
        string documentName,
        string originalTranscript,
        IReadOnlyDictionary<string, string> variants,
        bool isShowingOriginal,
        int latencyMs,
        int? promptTokens = null,
        int? candidateTokens = null,
        double? estimatedCostUsd = null,
        IReadOnlyDictionary<string, int>? stageTimings = null)
    {
        Id = id;
        Timestamp = timestamp;
        DurationSeconds = durationSeconds;
        ActiveMode = activeMode;
        ModelId = modelId ?? GeminiModelInfo.DefaultModelId;
        TargetAppName = targetAppName ?? string.Empty;
        ActionTag = actionTag;
        TargetBundleId = targetBundleId ?? string.Empty;
        TargetAppCategory = targetAppCategory ?? string.Empty;
        WindowTitle = windowTitle ?? string.Empty;
        DocumentName = documentName ?? string.Empty;
        OriginalTranscript = originalTranscript ?? string.Empty;
        Variants = variants is null
            ? EmptyVariants
            : new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(variants, StringComparer.Ordinal));
        IsShowingOriginal = isShowingOriginal;
        LatencyMs = latencyMs;
        PromptTokens = promptTokens;
        CandidateTokens = candidateTokens;
        EstimatedCostUsd = estimatedCostUsd;
        StageTimings = stageTimings is null
            ? null
            : new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(stageTimings, StringComparer.Ordinal));
    }

    /// <summary>Gets the unique identifier of the record.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public DateTimeOffset Timestamp { get; init; }

    /// <summary>Gets the recorded speech duration in seconds.</summary>
    public double DurationSeconds { get; init; }

    /// <summary>Gets the currently displayed output mode.</summary>
    public OutputMode ActiveMode { get; init; }

    /// <summary>Gets the model identifier that generated the transcript.</summary>
    public string ModelId { get; init; }

    /// <summary>Gets the target application display name.</summary>
    public string TargetAppName { get; init; }

    /// <summary>Gets the optional Smart Contextual classification tag.</summary>
    public string? ActionTag { get; init; }

    /// <summary>Gets the target application bundle identifier or executable name.</summary>
    public string TargetBundleId { get; init; }

    /// <summary>Gets the resolved target application category.</summary>
    public string TargetAppCategory { get; init; }

    /// <summary>Gets the target window title.</summary>
    public string WindowTitle { get; init; }

    /// <summary>Gets the target document name or sanitized URL path.</summary>
    public string DocumentName { get; init; }

    /// <summary>Gets the original unpolished transcript text.</summary>
    public string OriginalTranscript { get; init; }

    /// <summary>Gets the map of mode raw values to formatted outputs.</summary>
    public IReadOnlyDictionary<string, string> Variants { get; init; }

    /// <summary>Gets a value indicating whether the UI is showing the original transcript.</summary>
    public bool IsShowingOriginal { get; init; }

    /// <summary>Gets the end-to-end processing latency in milliseconds.</summary>
    public int LatencyMs { get; init; }

    /// <summary>Gets the optional actual prompt token count reported by the model.</summary>
    public int? PromptTokens { get; init; }

    /// <summary>Gets the optional actual candidate token count reported by the model.</summary>
    public int? CandidateTokens { get; init; }

    /// <summary>Gets the optional recorded USD cost estimate.</summary>
    public double? EstimatedCostUsd { get; init; }

    /// <summary>Gets the optional stage timing breakdown in milliseconds.</summary>
    public IReadOnlyDictionary<string, int>? StageTimings { get; init; }

    /// <summary>Reconstructs an <see cref="ActiveAppContext"/> from the record's target metadata.</summary>
    public ActiveAppContext TargetAppContext
    {
        get
        {
            if (TargetAppName.Length == 0
                && TargetBundleId.Length == 0
                && WindowTitle.Length == 0
                && DocumentName.Length == 0)
            {
                return ActiveAppContext.Empty;
            }

            string resolvedCategory = TargetAppCategory.Length == 0
                ? ActiveAppContext.Categorize(TargetBundleId, TargetAppName)
                : TargetAppCategory;

            return new ActiveAppContext(
                appName: TargetAppName,
                bundleId: TargetBundleId,
                category: resolvedCategory,
                windowTitle: WindowTitle,
                documentName: DocumentName);
        }
    }

    /// <summary>Gets the stored cost in USD when positive, or computes an estimate from duration and output words.</summary>
    public double EffectiveCostUsd
    {
        get
        {
            if (EstimatedCostUsd is > 0)
            {
                return EstimatedCostUsd.Value;
            }

            int outTok = Math.Max(1, (int)Math.Round(WordCount * 1.3, MidpointRounding.AwayFromZero));
            return GeminiPricingEstimator.CalculateCost(
                audioDurationSeconds: DurationSeconds,
                inputTokens: 120,
                outputTokens: outTok);
        }
    }

    /// <summary>Gets the actual total tokens when recorded, or the estimated input plus output token count.</summary>
    public int TotalTokens
    {
        get
        {
            if (PromptTokens is { } p && CandidateTokens is { } c)
            {
                return p + c;
            }

            int inToks = GeminiPricingEstimator.EstimateAudioTokens(DurationSeconds) + 120;
            int outToks = Math.Max(1, (int)Math.Round(WordCount * 1.3, MidpointRounding.AwayFromZero));
            return inToks + outToks;
        }
    }

    /// <summary>Gets the compact formatted token badge string.</summary>
    public string FormattedTokens
    {
        get
        {
            int total = TotalTokens;
            if (total >= 1_000_000)
            {
                return $"{(total / 1_000_000.0).ToString("F1", CultureInfo.InvariantCulture)}M tok";
            }

            if (total >= 1_000)
            {
                return $"{(total / 1_000.0).ToString("F1", CultureInfo.InvariantCulture)}k tok";
            }

            return $"{total} tok";
        }
    }

    /// <summary>Gets the currently active text variant, or the original transcript when showing original.</summary>
    public string DisplayedText
    {
        get
        {
            if (IsShowingOriginal)
            {
                return OriginalTranscript;
            }

            return Variants.TryGetValue(ActiveMode.ToRawValue(), out string? variant)
                ? variant
                : OriginalTranscript;
        }
    }

    /// <summary>Gets the word count of <see cref="DisplayedText"/>.</summary>
    public int WordCount => GeminiPricingEstimator.CountWords(DisplayedText);

    /// <summary>Gets the word count of <see cref="OriginalTranscript"/>.</summary>
    public int SpokenWordCount => GeminiPricingEstimator.CountWords(OriginalTranscript);

    /// <summary>Gets the speaking pace in words per minute when duration is at least one second.</summary>
    public int WordsPerMinute
    {
        get
        {
            int count = SpokenWordCount;
            if (!double.IsFinite(DurationSeconds) || DurationSeconds < 1.0 || count <= 0)
            {
                return 0;
            }

            double minutes = DurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(count / minutes, MidpointRounding.AwayFromZero));
        }
    }

    /// <summary>Gets the formatted local timestamp and optional recording duration.</summary>
    public string FormattedTimeAndDuration => FormatTimeAndDuration();

    /// <summary>Gets the formatted local day header for history grouping.</summary>
    public string DaySectionHeader => FormatDaySectionHeader();

    /// <summary>Creates a new <see cref="DictationRecord"/> matching Swift's convenience initializer.</summary>
    public static DictationRecord Create(
        double durationSeconds,
        OutputMode activeMode,
        string modelId,
        string targetAppName,
        string originalTranscript,
        string structuredOutput,
        int latencyMs,
        Guid? id = null,
        DateTimeOffset? timestamp = null,
        string? actionTag = null,
        string targetBundleId = "",
        string targetAppCategory = "",
        string windowTitle = "",
        string documentName = "",
        bool isShowingOriginal = false,
        int? promptTokens = null,
        int? candidateTokens = null,
        double? estimatedCostUsd = null,
        IReadOnlyDictionary<string, int>? stageTimings = null,
        TimeProvider? timeProvider = null)
    {
        string resolvedOriginal = string.IsNullOrEmpty(originalTranscript)
            ? (structuredOutput ?? string.Empty)
            : originalTranscript;

        Dictionary<string, string> variants = new(StringComparer.Ordinal)
        {
            [activeMode.ToRawValue()] = structuredOutput ?? string.Empty,
        };

        return new DictationRecord(
            id: id ?? Guid.NewGuid(),
            timestamp: timestamp ?? (timeProvider ?? TimeProvider.System).GetUtcNow(),
            durationSeconds: durationSeconds,
            activeMode: activeMode,
            modelId: modelId,
            targetAppName: targetAppName,
            actionTag: actionTag,
            targetBundleId: targetBundleId,
            targetAppCategory: targetAppCategory,
            windowTitle: windowTitle,
            documentName: documentName,
            originalTranscript: resolvedOriginal,
            variants: variants,
            isShowingOriginal: isShowingOriginal,
            latencyMs: latencyMs,
            promptTokens: promptTokens,
            candidateTokens: candidateTokens,
            estimatedCostUsd: estimatedCostUsd,
            stageTimings: stageTimings);
    }

    /// <summary>Returns a copy of this record with an added or replaced output variant.</summary>
    public DictationRecord WithVariant(OutputMode mode, string text)
    {
        Dictionary<string, string> updated = new(Variants, StringComparer.Ordinal)
        {
            [mode.ToRawValue()] = text ?? string.Empty,
        };
        return this with { Variants = new ReadOnlyDictionary<string, string>(updated) };
    }

    /// <summary>Formats the record's cost in the requested currency and exchange rate.</summary>
    public string FormattedCost(UsageCurrency currency = UsageCurrency.Inr, double usdToInrRate = 86.50) =>
        GeminiPricingEstimator.FormatCost(EffectiveCostUsd, currency, usdToInrRate);

    /// <summary>Formats the record timestamp and optional duration using the specified time zone and culture.</summary>
    public string FormatTimeAndDuration(TimeZoneInfo? timeZone = null, CultureInfo? culture = null)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(Timestamp, timeZone ?? TimeZoneInfo.Local);
        string timeStr = local.ToString("hh:mm tt", culture ?? CultureInfo.InvariantCulture);
        if (!double.IsFinite(DurationSeconds) || DurationSeconds <= 0)
        {
            return timeStr;
        }

        int totalSecs = Math.Max(1, (int)Math.Round(DurationSeconds, MidpointRounding.AwayFromZero));
        int mins = totalSecs / 60;
        int secs = totalSecs % 60;
        return $"{timeStr} | {mins:D2}:{secs:D2}";
    }

    /// <summary>Formats the day section header using the specified time zone and culture.</summary>
    public string FormatDaySectionHeader(TimeZoneInfo? timeZone = null, CultureInfo? culture = null)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(Timestamp, timeZone ?? TimeZoneInfo.Local);
        return local.ToString("ddd, MMM d, yyyy", culture ?? CultureInfo.InvariantCulture);
    }

    /// <summary>Compares two <see cref="DictationRecord"/> instances structurally, including dictionary contents.</summary>
    public bool Equals(DictationRecord? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return Id == other.Id
            && Timestamp == other.Timestamp
            && DurationSeconds.Equals(other.DurationSeconds)
            && ActiveMode == other.ActiveMode
            && string.Equals(ModelId, other.ModelId, StringComparison.Ordinal)
            && string.Equals(TargetAppName, other.TargetAppName, StringComparison.Ordinal)
            && string.Equals(ActionTag, other.ActionTag, StringComparison.Ordinal)
            && string.Equals(TargetBundleId, other.TargetBundleId, StringComparison.Ordinal)
            && string.Equals(TargetAppCategory, other.TargetAppCategory, StringComparison.Ordinal)
            && string.Equals(WindowTitle, other.WindowTitle, StringComparison.Ordinal)
            && string.Equals(DocumentName, other.DocumentName, StringComparison.Ordinal)
            && string.Equals(OriginalTranscript, other.OriginalTranscript, StringComparison.Ordinal)
            && DictionariesEqual(Variants, other.Variants)
            && IsShowingOriginal == other.IsShowingOriginal
            && LatencyMs == other.LatencyMs
            && PromptTokens == other.PromptTokens
            && CandidateTokens == other.CandidateTokens
            && Nullable.Equals(EstimatedCostUsd, other.EstimatedCostUsd)
            && NullableDictionariesEqual(StageTimings, other.StageTimings);
    }

    /// <summary>Computes a structural hash code consistent with <see cref="Equals(DictationRecord?)"/>.</summary>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Id);
        hash.Add(Timestamp);
        hash.Add(DurationSeconds);
        hash.Add(ActiveMode);
        hash.Add(ModelId, StringComparer.Ordinal);
        hash.Add(TargetAppName, StringComparer.Ordinal);
        hash.Add(ActionTag, StringComparer.Ordinal);
        hash.Add(TargetBundleId, StringComparer.Ordinal);
        hash.Add(TargetAppCategory, StringComparer.Ordinal);
        hash.Add(WindowTitle, StringComparer.Ordinal);
        hash.Add(DocumentName, StringComparer.Ordinal);
        hash.Add(OriginalTranscript, StringComparer.Ordinal);
        hash.Add(ComputeDictionaryHash(Variants));
        hash.Add(IsShowingOriginal);
        hash.Add(LatencyMs);
        hash.Add(PromptTokens);
        hash.Add(CandidateTokens);
        hash.Add(EstimatedCostUsd);
        hash.Add(StageTimings is null ? 0 : ComputeDictionaryHash(StageTimings));
        return hash.ToHashCode();
    }

    private static bool DictionariesEqual<TValue>(
        IReadOnlyDictionary<string, TValue> left,
        IReadOnlyDictionary<string, TValue> right)
        where TValue : IEquatable<TValue>
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, TValue value) in left)
        {
            if (!right.TryGetValue(key, out TValue? otherValue) || !value.Equals(otherValue))
            {
                return false;
            }
        }

        return true;
    }

    private static bool NullableDictionariesEqual(
        IReadOnlyDictionary<string, int>? left,
        IReadOnlyDictionary<string, int>? right)
    {
        if (left is null && right is null)
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return DictionariesEqual(left, right);
    }

    private static int ComputeDictionaryHash<TValue>(IReadOnlyDictionary<string, TValue> dict)
        where TValue : notnull
    {
        int xorHash = dict.Count;
        foreach ((string key, TValue value) in dict)
        {
            xorHash ^= HashCode.Combine(StringComparer.Ordinal.GetHashCode(key), value.GetHashCode());
        }

        return xorHash;
    }
}
