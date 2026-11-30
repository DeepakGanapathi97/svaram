namespace Svaram.Models;

/// <summary>Provides raw values, titles, and icon identifiers for <see cref="AppearancePreference"/>.</summary>
public static class AppearancePreferenceExtensions
{
    /// <summary>Gets all appearance preferences in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<AppearancePreference> AllCases { get; } =
    [
        AppearancePreference.System,
        AppearancePreference.Light,
        AppearancePreference.Dark,
    ];

    /// <summary>Parses a persisted Swift raw value string into an <see cref="AppearancePreference"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out AppearancePreference preference)
    {
        switch (rawValue)
        {
            case "system":
                preference = AppearancePreference.System;
                return true;
            case "light":
                preference = AppearancePreference.Light;
                return true;
            case "dark":
                preference = AppearancePreference.Dark;
                return true;
            default:
                preference = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the preference.</summary>
    public static string ToRawValue(this AppearancePreference preference) => preference switch
    {
        AppearancePreference.System => "system",
        AppearancePreference.Light => "light",
        AppearancePreference.Dark => "dark",
        _ => throw new ArgumentOutOfRangeException(nameof(preference), preference, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this AppearancePreference preference) => preference.ToRawValue();

    /// <summary>Returns the display title for the appearance preference.</summary>
    public static string GetTitle(this AppearancePreference preference) => preference switch
    {
        AppearancePreference.System => "System",
        AppearancePreference.Light => "Light",
        AppearancePreference.Dark => "Dark",
        _ => throw new ArgumentOutOfRangeException(nameof(preference), preference, null),
    };

    /// <summary>Returns the Svaram icon name for the appearance preference.</summary>
    public static string GetSvaramIconName(this AppearancePreference preference) => preference switch
    {
        AppearancePreference.System => "monitor",
        AppearancePreference.Light => "sun",
        AppearancePreference.Dark => "moon",
        _ => throw new ArgumentOutOfRangeException(nameof(preference), preference, null),
    };
}
