using System;
using System.Collections.Generic;
using System.Globalization;

namespace Svaram.Core.Models;

public enum HubTab
{
    Studio,
    Transcripts,
    Vocabulary,
    Preferences,
    HowItWorks
}

public enum HistoryRetentionOption
{
    ThirtyDays,
    SevenDays,
    TwentyFourHours,
    OneHour
}

public static class HistoryRetentionExtensions
{
    public static readonly IReadOnlyList<HistoryRetentionOption> All =
    [
        HistoryRetentionOption.ThirtyDays,
        HistoryRetentionOption.SevenDays,
        HistoryRetentionOption.TwentyFourHours,
        HistoryRetentionOption.OneHour
    ];

    public static string StorageKey(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30_days",
        HistoryRetentionOption.SevenDays => "7_days",
        HistoryRetentionOption.TwentyFourHours => "24_hours",
        HistoryRetentionOption.OneHour => "1_hour",
        _ => "7_days"
    };

    public static HistoryRetentionOption ParseStorageKey(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "30_days" or "thirtydays" => HistoryRetentionOption.ThirtyDays,
        "7_days" or "sevendays" => HistoryRetentionOption.SevenDays,
        "24_hours" or "twentyfourhours" => HistoryRetentionOption.TwentyFourHours,
        "1_hour" or "onehour" => HistoryRetentionOption.OneHour,
        _ => HistoryRetentionOption.SevenDays
    };

    public static string DisplayName(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30 Days",
        HistoryRetentionOption.SevenDays => "7 Days",
        HistoryRetentionOption.TwentyFourHours => "24 Hours",
        HistoryRetentionOption.OneHour => "1 Hour",
        _ => "7 Days"
    };

    public static TimeSpan MaxAge(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => TimeSpan.FromDays(30),
        HistoryRetentionOption.SevenDays => TimeSpan.FromDays(7),
        HistoryRetentionOption.TwentyFourHours => TimeSpan.FromHours(24),
        HistoryRetentionOption.OneHour => TimeSpan.FromHours(1),
        _ => TimeSpan.FromDays(7)
    };
}

public enum UsageCurrency
{
    Inr,
    Usd
}

public static class UsageCurrencyExtensions
{
    public static readonly IReadOnlyList<UsageCurrency> All = [UsageCurrency.Inr, UsageCurrency.Usd];

    public static string Code(this UsageCurrency currency) => currency == UsageCurrency.Inr ? "INR" : "USD";
    public static string Symbol(this UsageCurrency currency) => currency == UsageCurrency.Inr ? "\u20B9" : "$";
    public static string DisplayName(this UsageCurrency currency) => currency == UsageCurrency.Inr ? "\u20B9 INR" : "$ USD";

    public static UsageCurrency ParseCode(string? raw) =>
        string.Equals(raw?.Trim(), "USD", StringComparison.OrdinalIgnoreCase)
            ? UsageCurrency.Usd
            : UsageCurrency.Inr;

    public static bool IsDeviceInIndia()
    {
        try
        {
            string region = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            string iso = RegionInfo.CurrentRegion.ISOCurrencySymbol;
            return string.Equals(region, "IN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(iso, "INR", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static UsageCurrency DefaultCurrency() => IsDeviceInIndia() ? UsageCurrency.Inr : UsageCurrency.Usd;
}

public sealed record UsageEvent(
    Guid Id,
    DateTimeOffset Timestamp,
    double AudioDurationSeconds,
    int InputTokens,
    int OutputTokens,
    int WordCount,
    bool IsPolished,
    string ModelStt = "gemini-3.5-flash-lite",
    string? ModelRewriter = null,
    double EstimatedCostUsd = 0);

public static class GeminiPricingEstimator
{
    // Gemini 3.5 Flash-Lite rates: $0.30 / 1M input tokens, $2.50 / 1M output tokens
    public const double CostPerInputToken = 0.30 / 1_000_000.0;
    public const double CostPerOutputToken = 2.50 / 1_000_000.0;

    public static int EstimateAudioTokens(double durationSeconds) =>
        Math.Max(0, (int)Math.Round(durationSeconds * 32.0));

    public static int EstimateTextTokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return Math.Max(1, (int)Math.Ceiling(text.Trim().Length / 3.8));
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        int count = 0;
        bool inWord = false;
        foreach (char ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (inWord)
                {
                    count++;
                    inWord = false;
                }
            }
            else
            {
                inWord = true;
            }
        }
        if (inWord) count++;
        return count;
    }

    public static double CalculateCost(
        int? actualPromptTokens = null,
        int? actualCandidateTokens = null,
        double audioDurationSeconds = 0,
        int inputTokens = 0,
        int outputTokens = 0,
        bool isPolished = false)
    {
        _ = isPolished;
        int finalInputTokens = actualPromptTokens is > 0
            ? actualPromptTokens.Value
            : EstimateAudioTokens(audioDurationSeconds) + inputTokens;

        int finalOutputTokens = actualCandidateTokens is > 0
            ? actualCandidateTokens.Value
            : Math.Max(1, outputTokens);

        return (finalInputTokens * CostPerInputToken) + (finalOutputTokens * CostPerOutputToken);
    }
}

public sealed record UsageSummary(
    double AudioDurationSeconds = 0,
    int TotalTokens = 0,
    int TotalWords = 0,
    double EstimatedCostUsd = 0,
    int SessionCount = 0,
    int PolishedCount = 0,
    int DirectCount = 0)
{
    public int WordsPerMinute
    {
        get
        {
            if (AudioDurationSeconds < 1.0 || TotalWords <= 0) return 0;
            double minutes = AudioDurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(TotalWords / minutes));
        }
    }

    public string FormattedWpm => WordsPerMinute > 0 ? $"{WordsPerMinute} WPM" : "-- WPM";

    public string FormattedWords
    {
        get
        {
            if (TotalWords >= 1_000_000) return $"{(TotalWords / 1_000_000.0).ToString("F1", CultureInfo.InvariantCulture)}M words";
            if (TotalWords >= 10_000) return $"{(TotalWords / 1_000.0).ToString("F1", CultureInfo.InvariantCulture)}k words";
            return $"{TotalWords.ToString("N0", CultureInfo.InvariantCulture)} words";
        }
    }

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

    public string FormattedCost(UsageCurrency currency = UsageCurrency.Usd, double usdToInrRate = 86.50)
    {
        double amount = currency == UsageCurrency.Inr ? EstimatedCostUsd * usdToInrRate : EstimatedCostUsd;
        string symbol = currency.Symbol();
        if (amount <= 0.00001) return $"{symbol}0.00";
        return amount < 0.01
            ? $"{symbol}{amount.ToString("F3", CultureInfo.InvariantCulture)}"
            : $"{symbol}{amount.ToString("F2", CultureInfo.InvariantCulture)}";
    }
}

public enum PillStateKind
{
    Resting,
    ListeningPtt,
    ListeningLocked,
    Processing,
    Completed,
    Error
}

public sealed record PillIndicatorState(PillStateKind Kind, string Message = "")
{
    public static readonly PillIndicatorState Resting = new(PillStateKind.Resting);
    public static PillIndicatorState ListeningPtt() => new(PillStateKind.ListeningPtt);
    public static PillIndicatorState ListeningLocked() => new(PillStateKind.ListeningLocked);
    public static PillIndicatorState Processing(string msg) => new(PillStateKind.Processing, msg);
    public static PillIndicatorState Completed(string msg) => new(PillStateKind.Completed, msg);
    public static PillIndicatorState Error(string msg) => new(PillStateKind.Error, msg);

    public bool IsListening => Kind is PillStateKind.ListeningPtt or PillStateKind.ListeningLocked;
    public bool IsResting => Kind == PillStateKind.Resting;
}

public enum VerificationStateKind
{
    Idle,
    Verifying,
    Valid,
    Invalid
}

public sealed record ApiKeyVerificationState(
    VerificationStateKind Kind,
    int ModelCount = 0,
    string ErrorMessage = "")
{
    public static readonly ApiKeyVerificationState Idle = new(VerificationStateKind.Idle);
    public static readonly ApiKeyVerificationState Verifying = new(VerificationStateKind.Verifying);
    public static ApiKeyVerificationState Valid(int count) => new(VerificationStateKind.Valid, ModelCount: count);
    public static ApiKeyVerificationState Invalid(string message) => new(VerificationStateKind.Invalid, ErrorMessage: message);
}

public sealed record DiagnosticSnapshot(
    bool MicPermissionGranted,
    bool HasCaptureDevice,
    string DefaultMicName,
    bool HotkeyHookActive,
    bool LastTargetElevated,
    string LastPasteDiagnostic);
