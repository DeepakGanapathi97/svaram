namespace Svaram.Models;

/// <summary>Provides raw values, titles, and detail copy for <see cref="SetupStepID"/>.</summary>
public static class SetupStepIDExtensions
{
    /// <summary>Gets all setup step identifiers in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<SetupStepID> AllCases { get; } =
    [
        SetupStepID.Microphone,
        SetupStepID.Accessibility,
        SetupStepID.Shortcut,
        SetupStepID.TryIt,
    ];

    /// <summary>Parses a Swift raw value string into a <see cref="SetupStepID"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out SetupStepID stepId)
    {
        switch (rawValue)
        {
            case "microphone":
                stepId = SetupStepID.Microphone;
                return true;
            case "accessibility":
                stepId = SetupStepID.Accessibility;
                return true;
            case "shortcut":
                stepId = SetupStepID.Shortcut;
                return true;
            case "tryIt":
                stepId = SetupStepID.TryIt;
                return true;
            default:
                stepId = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the setup step.</summary>
    public static string ToRawValue(this SetupStepID stepId) => stepId switch
    {
        SetupStepID.Microphone => "microphone",
        SetupStepID.Accessibility => "accessibility",
        SetupStepID.Shortcut => "shortcut",
        SetupStepID.TryIt => "tryIt",
        _ => throw new ArgumentOutOfRangeException(nameof(stepId), stepId, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this SetupStepID stepId) => stepId.ToRawValue();

    /// <summary>Returns the default title for the setup step.</summary>
    public static string GetTitle(this SetupStepID stepId) => stepId switch
    {
        SetupStepID.Microphone => "Allow the microphone",
        SetupStepID.Accessibility => "Allow pasting",
        SetupStepID.Shortcut => "Choose your shortcut",
        SetupStepID.TryIt => "Try a dictation",
        _ => throw new ArgumentOutOfRangeException(nameof(stepId), stepId, null),
    };

    /// <summary>Returns the default detail description for the setup step.</summary>
    public static string GetDetail(this SetupStepID stepId) => stepId switch
    {
        SetupStepID.Microphone => "Svaram listens only while you are dictating.",
        SetupStepID.Accessibility => "macOS asks for Accessibility access so Svaram can paste into the app you are using.",
        SetupStepID.Shortcut => "Hold it to speak and release to stop, or double-tap to lock hands-free.",
        SetupStepID.TryIt => "Say a sentence in Studio and watch it appear in the draft.",
        _ => throw new ArgumentOutOfRangeException(nameof(stepId), stepId, null),
    };
}
