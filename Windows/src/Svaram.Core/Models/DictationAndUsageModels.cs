using System.Globalization;
using System.Text.Json.Serialization;

namespace Svaram.Core.Models;

public sealed record GeminiModelInfo(
    string ModelId,
    string DisplayName,
    string Badge,
    string Subtitle,
    bool IsRecommended)
{
    public static IReadOnlyList<GeminiModelInfo> BuiltInModels { get; } =
    [
        new GeminiModelInfo(
            ModelId: GeminiPricingEstimator.ActiveModelId,
            DisplayName: "Gemini 3.5 Flash-Lite",
            Badge: "Active",
            Subtitle: "High-speed speech recognition and intelligent formatting",
            IsRecommended: true)
    ];
}

public sealed record DictationRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public double AudioDurationSeconds { get; init; }
    public int ProcessLatencyMs { get; init; }
    public string OutputModeKey { get; init; } = OutputMode.SmartContextual.ToStorageKey();
    public string ModelId { get; init; } = GeminiPricingEstimator.ActiveModelId;
    public string TargetAppName { get; init; } = "Windows";
    public string TargetAppCategory { get; init; } = "General";
    public string OriginalTranscript { get; init; } = string.Empty;
    public Dictionary<string, string> ModeHistoryText { get; init; } = new(StringComparer.Ordinal);
    public bool IsShowingOriginal { get; init; }
    public bool IsVoiceEnhance { get; init; }
    public string? ActiveModeLabel { get; init; }
    public int? PromptTokens { get; init; }
    public int? CandidateTokens { get; init; }
    public double? EstimatedCostUsd { get; init; }
    public int? AudioRecordMs { get; init; }
    public int? ApiTtftMs { get; init; }
    public int? ApiTotalMs { get; init; }
    public int? TextInsertionMs { get; init; }
    public int? TotalTurnaroundMs { get; init; }
    public string? InsertionMethod { get; init; }

    [JsonIgnore]
    public OutputMode OutputMode => OutputModeExtensions.FromStorageKey(OutputModeKey);

    [JsonIgnore]
    public string EffectiveModeLabel => string.IsNullOrWhiteSpace(ActiveModeLabel) ? OutputMode.DisplayName() : ActiveModeLabel!;

    [JsonIgnore]
    public string FormattedText =>
        ModeHistoryText.TryGetValue(OutputModeKey, out string? txt) && !string.IsNullOrWhiteSpace(txt)
            ? txt
            : OriginalTranscript;

    [JsonIgnore]
    public string DisplayedText => IsShowingOriginal ? OriginalTranscript : FormattedText;

    [JsonIgnore]
    public int WordCount => DisplayedText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    [JsonIgnore]
    public int WordsPerMinute
    {
        get
        {
            if (AudioDurationSeconds < 1.0 || WordCount <= 0)
            {
                return 0;
            }
            double minutes = AudioDurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(WordCount / minutes));
        }
    }

    [JsonIgnore]
    public double EffectiveCostUsd
    {
        get
        {
            if (EstimatedCostUsd.HasValue && EstimatedCostUsd.Value > 0)
            {
                return EstimatedCostUsd.Value;
            }
            int outTok = Math.Max(1, (int)Math.Round(WordCount * 1.3));
            return GeminiPricingEstimator.CalculateCost(
                audioDurationSeconds: AudioDurationSeconds,
                inputTokens: 120,
                outputTokens: outTok,
                isPolished: OutputMode != OutputMode.Transcript);
        }
    }

    [JsonIgnore]
    public int TotalTokens
    {
        get
        {
            if (PromptTokens.HasValue && CandidateTokens.HasValue)
            {
                return PromptTokens.Value + CandidateTokens.Value;
            }
            int inTok = GeminiPricingEstimator.EstimateAudioTokens(AudioDurationSeconds) + 120;
            int outTok = Math.Max(1, (int)Math.Round(WordCount * 1.3));
            return inTok + outTok;
        }
    }

    [JsonIgnore]
    public string FormattedTokens
    {
        get
        {
            int total = TotalTokens;
            if (total >= 1_000_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{total / 1_000_000.0:0.0}M tok");
            }
            if (total >= 1_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{total / 1_000.0:0.0}k tok");
            }
            return $"{total} tok";
        }
    }

    [JsonIgnore]
    public string FormattedTimeAndDuration
    {
        get
        {
            string timeStr = CreatedAt.ToLocalTime().ToString("hh:mm tt", CultureInfo.InvariantCulture);
            int totalSecs = Math.Max(1, (int)Math.Round(AudioDurationSeconds));
            int mins = totalSecs / 60;
            int secs = totalSecs % 60;
            return $"{timeStr} | {mins:00}:{secs:00}";
        }
    }

    [JsonIgnore]
    public string DaySectionHeader => CreatedAt.ToLocalTime().ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);

    public string FormattedCost(UsageCurrency currency = UsageCurrency.Inr, double usdToInrRate = 86.50)
    {
        double amount = currency == UsageCurrency.Inr ? EffectiveCostUsd * usdToInrRate : EffectiveCostUsd;
        string symbol = currency.Symbol();
        if (amount <= 0.00001)
        {
            return $"{symbol}0.00";
        }
        return amount < 0.01
            ? string.Create(CultureInfo.InvariantCulture, $"{symbol}{amount:0.000}")
            : string.Create(CultureInfo.InvariantCulture, $"{symbol}{amount:0.00}");
    }

    public string TextForMode(OutputMode mode)
    {
        if (mode == OutputMode.Transcript)
        {
            return !string.IsNullOrWhiteSpace(OriginalTranscript) ? OriginalTranscript : FormattedText;
        }
        if (ModeHistoryText.TryGetValue(mode.ToStorageKey(), out string? cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }
        return mode == OutputMode ? FormattedText : string.Empty;
    }

    public static DictationRecord Create(
        double audioDurationSeconds,
        OutputMode mode,
        string modelId,
        string targetAppName,
        string targetAppCategory,
        string originalTranscript,
        string structuredOutput,
        int latencyMs,
        int? promptTokens = null,
        int? candidateTokens = null,
        double? estimatedCostUsd = null,
        bool isVoiceEnhance = false,
        string? activeModeLabel = null,
        DateTimeOffset? createdAt = null,
        int? audioRecordMs = null,
        int? apiTtftMs = null,
        int? apiTotalMs = null,
        int? textInsertionMs = null,
        int? totalTurnaroundMs = null,
        string? insertionMethod = null)
    {
        string safeOrig = string.IsNullOrWhiteSpace(originalTranscript) ? structuredOutput : originalTranscript;
        string key = mode.ToStorageKey();
        return new DictationRecord
        {
            Id = Guid.NewGuid(),
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            AudioDurationSeconds = audioDurationSeconds,
            ProcessLatencyMs = latencyMs,
            OutputModeKey = key,
            ModelId = modelId,
            TargetAppName = targetAppName,
            TargetAppCategory = targetAppCategory,
            OriginalTranscript = safeOrig,
            ModeHistoryText = new Dictionary<string, string>(StringComparer.Ordinal) { [key] = structuredOutput },
            IsVoiceEnhance = isVoiceEnhance,
            ActiveModeLabel = activeModeLabel,
            PromptTokens = promptTokens,
            CandidateTokens = candidateTokens,
            EstimatedCostUsd = estimatedCostUsd,
            AudioRecordMs = audioRecordMs ?? (int)Math.Round(audioDurationSeconds * 1000),
            ApiTtftMs = apiTtftMs,
            ApiTotalMs = apiTotalMs ?? latencyMs,
            TextInsertionMs = textInsertionMs,
            TotalTurnaroundMs = totalTurnaroundMs,
            InsertionMethod = insertionMethod
        };
    }
}

public enum UsageCurrency
{
    Inr,
    Usd
}

public static class UsageCurrencyExtensions
{
    public static string Symbol(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "₹",
        UsageCurrency.Usd => "$",
        _ => "₹"
    };

    public static string Code(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "INR",
        UsageCurrency.Usd => "USD",
        _ => "INR"
    };

    public static string DisplayName(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "₹ INR",
        UsageCurrency.Usd => "$ USD",
        _ => "₹ INR"
    };

    public static string ToStorageKey(this UsageCurrency currency) => currency.Code();

    public static UsageCurrency FromStorageKey(string? raw) => raw?.Trim().ToUpperInvariant() switch
    {
        "USD" => UsageCurrency.Usd,
        _ => UsageCurrency.Inr
    };

    public static UsageCurrency DefaultForLocale(RegionInfo? region = null)
    {
        try
        {
            RegionInfo effective = region ?? RegionInfo.CurrentRegion;
            if (effective.TwoLetterISORegionName.Equals("IN", StringComparison.OrdinalIgnoreCase) ||
                effective.ISOCurrencySymbol.Equals("INR", StringComparison.OrdinalIgnoreCase))
            {
                return UsageCurrency.Inr;
            }
            return UsageCurrency.Usd;
        }
        catch
        {
            return UsageCurrency.Inr;
        }
    }
}

public sealed record GeminiUsageMetadata(
    int PromptTokenCount = 0,
    int CandidatesTokenCount = 0,
    int ThoughtsTokenCount = 0,
    int TotalTokenCount = 0)
{
    public int EffectiveOutputTokens => CandidatesTokenCount + ThoughtsTokenCount;
}

public static class GeminiPricingEstimator
{
    public const string ActiveModelId = "gemini-3.5-flash-lite";
    public const double InputUsdPerMillionTokens = 0.30;
    public const double OutputUsdPerMillionTokens = 2.50;
    public const double CostPerInputToken = InputUsdPerMillionTokens / 1_000_000.0;
    public const double CostPerOutputToken = OutputUsdPerMillionTokens / 1_000_000.0;

    public static int EstimateAudioTokens(double durationSeconds) =>
        Math.Max(0, (int)Math.Round(Math.Max(0.0, durationSeconds) * 32.0));

    public static int EstimateTextTokens(string? text)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return 0;
        }
        return Math.Max(1, (int)Math.Ceiling(trimmed.Length / 3.8));
    }

    public static int CountWords(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    public static double CalculateCost(
        int? actualPromptTokens = null,
        int? actualCandidateTokens = null,
        double audioDurationSeconds = 0,
        int inputTokens = 0,
        int outputTokens = 0,
        bool isPolished = false)
    {
        _ = isPolished;
        int finalInputTokens = actualPromptTokens.HasValue && actualPromptTokens.Value > 0
            ? actualPromptTokens.Value
            : EstimateAudioTokens(audioDurationSeconds) + Math.Max(0, inputTokens);

        int finalOutputTokens = actualCandidateTokens.HasValue && actualCandidateTokens.Value > 0
            ? actualCandidateTokens.Value
            : Math.Max(1, outputTokens);

        return (finalInputTokens * CostPerInputToken) + (finalOutputTokens * CostPerOutputToken);
    }
}

public sealed record UsageEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public double AudioDurationSeconds { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public int WordCount { get; init; }
    public bool IsPolished { get; init; }
    public string ModelStt { get; init; } = GeminiPricingEstimator.ActiveModelId;
    public string? ModelRewriter { get; init; }
    public double EstimatedCostUsd { get; init; }
    public bool IsEstimated { get; init; }
}

public sealed record UsageSummary
{
    public double AudioDurationSeconds { get; init; }
    public int TotalTokens { get; init; }
    public int TotalWords { get; init; }
    public double EstimatedCostUsd { get; init; }
    public int SessionCount { get; init; }
    public int PolishedCount { get; init; }
    public int DirectCount { get; init; }
    public bool ContainsEstimatedEntries { get; init; }

    public int WordsPerMinute
    {
        get
        {
            if (AudioDurationSeconds < 1.0 || TotalWords <= 0)
            {
                return 0;
            }
            double minutes = AudioDurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(TotalWords / minutes));
        }
    }

    public string FormattedWpm => WordsPerMinute > 0 ? $"{WordsPerMinute} WPM" : "-- WPM";

    public string FormattedWords
    {
        get
        {
            if (TotalWords >= 1_000_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{TotalWords / 1_000_000.0:0.0}M words");
            }
            if (TotalWords >= 10_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{TotalWords / 1_000.0:0.0}k words");
            }
            return $"{TotalWords:N0} words";
        }
    }

    public string PreciseWordsFormatted => $"{TotalWords:N0} words";

    public string FormattedDuration
    {
        get
        {
            int total = (int)Math.Max(0, AudioDurationSeconds);
            int mins = total / 60;
            int secs = total % 60;
            return mins > 0 ? $"{mins}m {secs}s" : $"{secs}s";
        }
    }

    public string FormattedTokens
    {
        get
        {
            if (TotalTokens >= 1_000_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{TotalTokens / 1_000_000.0:0.0}M");
            }
            if (TotalTokens >= 1_000)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{TotalTokens / 1_000.0:0.0}k");
            }
            return $"{TotalTokens}";
        }
    }

    public string FormatCost(UsageCurrency currency = UsageCurrency.Inr, double usdToInrRate = 86.50)
    {
        double amount = currency == UsageCurrency.Inr ? EstimatedCostUsd * usdToInrRate : EstimatedCostUsd;
        string symbol = currency.Symbol();
        if (amount <= 0.00001)
        {
            return $"{symbol}0.00";
        }
        return amount < 0.01
            ? string.Create(CultureInfo.InvariantCulture, $"{symbol}{amount:0.000}")
            : string.Create(CultureInfo.InvariantCulture, $"{symbol}{amount:0.00}");
    }
}

public sealed record AppSettings
{
    public string SelectedOutputModeKey { get; init; } = OutputMode.SmartContextual.ToStorageKey();
    public string PromptPresetKey { get; init; } = PromptStructurePreset.StandardSpec.ToStorageKey();
    public string SelectedHotkeyKey { get; init; } = HotkeyOption.RightAlt.ToStorageKey();
    public string HistoryRetentionKey { get; init; } = HistoryRetentionOption.SevenDays.ToStorageKey();
    public string UsageCurrencyKey { get; init; } = UsageCurrency.Inr.ToStorageKey();
    public bool AutoPasteEnabled { get; init; } = true;
    public bool RestoreClipboardAfterPaste { get; init; } = true;
    public bool PlaySoundEffects { get; init; } = true;
    public bool ShowFloatingPill { get; init; } = true;
    public bool ContextAwarenessEnabled { get; init; } = true;
    public bool IncludeCursorContext { get; init; } = true;
    public bool EnableDynamicPersona { get; init; } = true;
    public bool SkipPolishing { get; init; }
    public bool LaunchAtLogin { get; init; }
    public bool SidebarShowsUsage { get; init; } = true;
    public bool HasSeededStarterHistory { get; init; }
    public List<string> CustomDictionaryWords { get; init; } = [];
    public Dictionary<string, string> ModeCustomStyles { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> SelectedModePresets { get; init; } = new(StringComparer.Ordinal);
}
