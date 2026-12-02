namespace Svaram.Models;

/// <summary>Provides raw values and parsing helpers for <see cref="DictationTarget"/>.</summary>
public static class DictationTargetExtensions
{
    /// <summary>Gets all dictation targets in canonical Swift order.</summary>
    public static IReadOnlyList<DictationTarget> AllCases { get; } =
    [
        DictationTarget.External,
        DictationTarget.Studio,
    ];

    /// <summary>Parses a Swift raw value string into a <see cref="DictationTarget"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out DictationTarget target)
    {
        switch (rawValue)
        {
            case "external":
                target = DictationTarget.External;
                return true;
            case "studio":
                target = DictationTarget.Studio;
                return true;
            default:
                target = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the dictation target.</summary>
    public static string ToRawValue(this DictationTarget target) => target switch
    {
        DictationTarget.External => "external",
        DictationTarget.Studio => "studio",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };
}
