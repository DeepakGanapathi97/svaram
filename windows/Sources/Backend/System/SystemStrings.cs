namespace Svaram.SystemServices;

/// <summary>Holds plain-language user-facing status copy for system delivery decisions.</summary>
public static class SystemStrings
{
    /// <summary>Floating pill completed status when dictated into Svaram Studio without an action tag.</summary>
    // macOS: AppState+VoiceSession.swift ("Added to Studio")
    public const string AddedToStudio = "Added to Studio";

    /// <summary>Floating pill status when pasting is skipped because the target app runs as administrator.</summary>
    // Windows: UIPI blocks SendInput into elevated windows
    public const string CopiedElevatedTarget = "Copied to clipboard (admin app)";

    /// <summary>Floating pill status when pasting is skipped because focus moved away from the target window.</summary>
    // Windows: foreground guard falls back to clipboard copy
    public const string CopiedFocusLost = "Copied to clipboard (window changed)";

    /// <summary>Formats the Studio completion status when Smart Contextual emits an action tag.</summary>
    // macOS: AppState+VoiceSession.swift ("Added as \(tag)")
    public static string FormatAddedAsTag(string actionTag) =>
        $"Added as {actionTag.Trim()}";

    /// <summary>Formats the transient processing status while pasting into the target app.</summary>
    // macOS: AppState+VoiceSession.swift ("Pasting into \(appName)")
    public static string FormatPastingIntoApp(string? appName)
    {
        string trimmed = (appName ?? string.Empty).Trim();
        return $"Pasting into {(trimmed.Length == 0 ? "active app" : trimmed)}";
    }
}
