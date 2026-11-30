namespace Svaram.Models;

/// <summary>Provides raw values, durations, and summary copy for <see cref="HistoryRetentionOption"/>.</summary>
public static class HistoryRetentionOptionExtensions
{
    /// <summary>Gets all history retention options in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<HistoryRetentionOption> AllCases { get; } =
    [
        HistoryRetentionOption.ThirtyDays,
        HistoryRetentionOption.SevenDays,
        HistoryRetentionOption.TwentyFourHours,
        HistoryRetentionOption.OneHour,
    ];

    /// <summary>Parses a persisted Swift raw value string into a <see cref="HistoryRetentionOption"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out HistoryRetentionOption option)
    {
        switch (rawValue)
        {
            case "30_days":
                option = HistoryRetentionOption.ThirtyDays;
                return true;
            case "7_days":
                option = HistoryRetentionOption.SevenDays;
                return true;
            case "24_hours":
                option = HistoryRetentionOption.TwentyFourHours;
                return true;
            case "1_hour":
                option = HistoryRetentionOption.OneHour;
                return true;
            default:
                option = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the retention option.</summary>
    public static string ToRawValue(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30_days",
        HistoryRetentionOption.SevenDays => "7_days",
        HistoryRetentionOption.TwentyFourHours => "24_hours",
        HistoryRetentionOption.OneHour => "1_hour",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this HistoryRetentionOption option) => option.ToRawValue();

    /// <summary>Returns the human-readable display name for the retention window.</summary>
    public static string GetDisplayName(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "30 Days",
        HistoryRetentionOption.SevenDays => "7 Days",
        HistoryRetentionOption.TwentyFourHours => "24 Hours",
        HistoryRetentionOption.OneHour => "1 Hour",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the maximum age in seconds before records expire.</summary>
    public static double GetMaxAgeSeconds(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => 30 * 24 * 3600.0,
        HistoryRetentionOption.SevenDays => 7 * 24 * 3600.0,
        HistoryRetentionOption.TwentyFourHours => 24 * 3600.0,
        HistoryRetentionOption.OneHour => 3600.0,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the explanatory summary description for preferences.</summary>
    public static string GetSummaryDescription(this HistoryRetentionOption option) => option switch
    {
        HistoryRetentionOption.ThirtyDays => "Recorded prompts older than 30 days are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.SevenDays => "Recorded prompts older than 7 days are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.TwentyFourHours => "Recorded prompts older than 24 hours are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.OneHour => "Recorded prompts older than 1 hour are automatically deleted at recurring intervals to keep memory light.",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };
}
