namespace Svaram.Models;

/// <summary>Provides raw values, titles, and icon identifiers for <see cref="HubTab"/>.</summary>
public static class HubTabExtensions
{
    /// <summary>Gets all hub tabs in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<HubTab> AllCases { get; } =
    [
        HubTab.Studio,
        HubTab.Transcripts,
        HubTab.Vocabulary,
        HubTab.Preferences,
        HubTab.Guide,
    ];

    /// <summary>Parses a Swift raw value string into a <see cref="HubTab"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out HubTab tab)
    {
        switch (rawValue)
        {
            case "Studio":
                tab = HubTab.Studio;
                return true;
            case "Transcripts":
                tab = HubTab.Transcripts;
                return true;
            case "Vocabulary":
                tab = HubTab.Vocabulary;
                return true;
            case "Preferences":
                tab = HubTab.Preferences;
                return true;
            case "Setup":
                tab = HubTab.Guide;
                return true;
            default:
                tab = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the tab.</summary>
    public static string ToRawValue(this HubTab tab) => tab switch
    {
        HubTab.Studio => "Studio",
        HubTab.Transcripts => "Transcripts",
        HubTab.Vocabulary => "Vocabulary",
        HubTab.Preferences => "Preferences",
        HubTab.Guide => "Setup",
        _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this HubTab tab) => tab.ToRawValue();

    /// <summary>Returns the top bar title displayed for the tab.</summary>
    public static string GetTopBarTitle(this HubTab tab) => tab.ToRawValue();

    /// <summary>Returns the Svaram icon name for the tab.</summary>
    public static string GetSvaramIconName(this HubTab tab) => tab switch
    {
        HubTab.Studio => "mic",
        HubTab.Transcripts => "history",
        HubTab.Vocabulary => "book",
        HubTab.Preferences => "sliders",
        HubTab.Guide => "help",
        _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, null),
    };
}
