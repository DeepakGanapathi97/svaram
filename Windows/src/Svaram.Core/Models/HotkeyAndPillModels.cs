namespace Svaram.Core.Models;

public enum HotkeyOption
{
    RightAlt,
    RightCtrl,
    LeftAlt
}

public static class HotkeyOptionExtensions
{
    public static IReadOnlyList<HotkeyOption> AllOptions { get; } =
    [
        HotkeyOption.RightAlt,
        HotkeyOption.RightCtrl,
        HotkeyOption.LeftAlt
    ];

    public static string ToStorageKey(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "RightAlt",
        HotkeyOption.RightCtrl => "RightCtrl",
        HotkeyOption.LeftAlt => "LeftAlt",
        _ => "RightAlt"
    };

    public static HotkeyOption FromStorageKey(string? raw) => raw?.Trim() switch
    {
        "RightAlt" or "Right Option" or "Right Alt" => HotkeyOption.RightAlt,
        "RightCtrl" or "Right Control" or "Right Ctrl" => HotkeyOption.RightCtrl,
        "LeftAlt" or "Left Option" or "Left Alt" => HotkeyOption.LeftAlt,
        _ => HotkeyOption.RightAlt
    };

    public static string DisplayName(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "Right Alt",
        HotkeyOption.RightCtrl => "Right Ctrl",
        HotkeyOption.LeftAlt => "Left Alt",
        _ => "Right Alt"
    };

    public static string Subtitle(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "Hold to speak or tap once to toggle hands-free dictation (Recommended).",
        HotkeyOption.RightCtrl => "Great when using international layouts where Right Alt acts as AltGr.",
        HotkeyOption.LeftAlt => "Hold >= 0.8s without chording Tab/keys to dictate.",
        _ => string.Empty
    };
}

public enum PillStatusKind
{
    Resting,
    Listening,
    Processing,
    Completed,
    Error
}

public sealed record PillIndicatorState(
    PillStatusKind Kind,
    string Headline,
    string Detail = "")
{
    public static PillIndicatorState Resting { get; } = new(PillStatusKind.Resting, "Ready");
    public static PillIndicatorState Listening(string label) => new(PillStatusKind.Listening, label);
    public static PillIndicatorState Processing(string label) => new(PillStatusKind.Processing, label);
    public static PillIndicatorState Completed(string preview) => new(PillStatusKind.Completed, preview);
    public static PillIndicatorState Error(string message) => new(PillStatusKind.Error, message);

    public bool IsCancelEnabled => Kind == PillStatusKind.Listening;
    public bool IsDismissible => Kind is PillStatusKind.Processing or PillStatusKind.Completed or PillStatusKind.Error;
    public bool IsSessionActive => Kind != PillStatusKind.Resting;

    public string GradientStartHex => Kind switch
    {
        PillStatusKind.Listening => "#EF4444",
        PillStatusKind.Processing => "#3B82F6",
        PillStatusKind.Completed => "#10B981",
        PillStatusKind.Error => "#F97316",
        _ => "#475569"
    };

    public string GradientEndHex => Kind switch
    {
        PillStatusKind.Listening => "#EC4899",
        PillStatusKind.Processing => "#8B5CF6",
        PillStatusKind.Completed => "#06B6D4",
        PillStatusKind.Error => "#EF4444",
        _ => "#334155"
    };

    public string AccentHex => GradientStartHex;

    public string StatusBadgeText => Kind switch
    {
        PillStatusKind.Listening => $"Listening • {CleanBadgeText(Headline)}",
        PillStatusKind.Processing => CleanBadgeText(Headline),
        PillStatusKind.Completed => string.IsNullOrWhiteSpace(CleanBadgeText(Headline)) ? "Inserted" : CleanBadgeText(Headline),
        PillStatusKind.Error => string.IsNullOrWhiteSpace(CleanBadgeText(Headline)) ? "Something went wrong" : CleanBadgeText(Headline),
        _ => "Ready"
    };

    public bool IsNoSpeechCompletion =>
        Kind == PillStatusKind.Completed &&
        (Headline.Contains("No speech", StringComparison.OrdinalIgnoreCase) ||
         Headline.Contains("Too short", StringComparison.OrdinalIgnoreCase));

    private static string CleanBadgeText(string raw)
    {
        string clean = (raw ?? string.Empty).Trim();
        string[] prefixes = ["✨", "⚡", "📋", "💬", "✉️", "✓", "★", "☆", "✳️", "✻"];
        foreach (string prefix in prefixes)
        {
            if (clean.StartsWith(prefix, StringComparison.Ordinal))
            {
                clean = clean[prefix.Length..].Trim();
                break;
            }
        }
        while (clean.EndsWith("...", StringComparison.Ordinal))
        {
            clean = clean[..^3].Trim();
        }
        while (clean.EndsWith('…'))
        {
            clean = clean[..^1].Trim();
        }
        return clean;
    }
}

public enum HubTab
{
    Record,
    History,
    Dictionaries,
    Settings,
    HowItWorks
}

public static class HubTabExtensions
{
    public static IReadOnlyList<HubTab> AllTabs { get; } =
    [
        HubTab.Record,
        HubTab.History,
        HubTab.Dictionaries,
        HubTab.Settings,
        HubTab.HowItWorks
    ];

    public static string DisplayName(this HubTab tab) => tab switch
    {
        HubTab.Record => "Record",
        HubTab.History => "History",
        HubTab.Dictionaries => "Dictionaries",
        HubTab.Settings => "Settings",
        HubTab.HowItWorks => "How It Works",
        _ => "Record"
    };
}

public enum HistoryRetentionOption
{
    ThirtyDays,
    SevenDays,
    OneDay,
    OneHour
}

public static class HistoryRetentionOptionExtensions
{
    public static IReadOnlyList<HistoryRetentionOption> AllOptions { get; } =
    [
        HistoryRetentionOption.ThirtyDays,
        HistoryRetentionOption.SevenDays,
        HistoryRetentionOption.OneDay,
        HistoryRetentionOption.OneHour
    ];

    public static string ToStorageKey(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30d",
        HistoryRetentionOption.SevenDays => "7d",
        HistoryRetentionOption.OneDay => "24h",
        HistoryRetentionOption.OneHour => "1h",
        _ => "30d"
    };

    public static HistoryRetentionOption FromStorageKey(string? raw) => raw?.Trim() switch
    {
        "7d" => HistoryRetentionOption.SevenDays,
        "24h" => HistoryRetentionOption.OneDay,
        "1h" => HistoryRetentionOption.OneHour,
        _ => HistoryRetentionOption.ThirtyDays
    };

    public static string Title(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30 days",
        HistoryRetentionOption.SevenDays => "7 days",
        HistoryRetentionOption.OneDay => "24 hours",
        HistoryRetentionOption.OneHour => "1 hour",
        _ => "30 days"
    };

    public static TimeSpan RetentionInterval(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => TimeSpan.FromDays(30),
        HistoryRetentionOption.SevenDays => TimeSpan.FromDays(7),
        HistoryRetentionOption.OneDay => TimeSpan.FromHours(24),
        HistoryRetentionOption.OneHour => TimeSpan.FromHours(1),
        _ => TimeSpan.FromDays(30)
    };

    public static string SummaryDescription(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "Dictation history is retained for 30 days and automatically purged afterward.",
        HistoryRetentionOption.SevenDays => "Dictation history is retained for 7 days and automatically purged afterward.",
        HistoryRetentionOption.OneDay => "Dictation history is retained for 24 hours and automatically purged afterward.",
        HistoryRetentionOption.OneHour => "Dictation history is purged automatically 1 hour after recording.",
        _ => string.Empty
    };
}

public enum ApiKeyVerificationKind
{
    Unverified,
    Checking,
    Valid,
    Invalid
}

public sealed record ApiKeyVerificationState(ApiKeyVerificationKind Kind, string Message = "")
{
    public static ApiKeyVerificationState Unverified { get; } = new(ApiKeyVerificationKind.Unverified);
    public static ApiKeyVerificationState Checking { get; } = new(ApiKeyVerificationKind.Checking);
    public static ApiKeyVerificationState Valid { get; } = new(ApiKeyVerificationKind.Valid);
    public static ApiKeyVerificationState Invalid(string message) => new(ApiKeyVerificationKind.Invalid, message);
}
