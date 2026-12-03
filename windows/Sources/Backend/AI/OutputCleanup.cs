using Svaram.Models;

namespace Svaram.AI;

/// <summary>Applies final mode-aware output sanitization and JSON/silence artifact cleanup.</summary>
public static class OutputCleanup
{
    /// <summary>Sanitizes final model output according to mode, context, and custom markdown rules.</summary>
    // macOS: AppState.sanitizeFinalOutput
    public static string SanitizeFinalOutput(
        string raw,
        OutputMode mode,
        ActiveAppContext? appContext = null,
        string customInstruction = "",
        bool? isCustomInstructionExplicit = null,
        string spokenOrSourceText = "",
        IReadOnlyList<string>? dictionaryTerms = null)
    {
        string safeRaw = raw ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string safeInstruction = customInstruction ?? string.Empty;
        string safeSource = spokenOrSourceText ?? string.Empty;

        bool explicitCustom = isCustomInstructionExplicit
            ?? !ModeStylePreset.IsBuiltInSystemInstruction(safeInstruction, mode);
        bool allowStars = mode == OutputMode.Direct || MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            customInstruction: safeInstruction,
            spokenOrSourceText: safeSource,
            isCustomInstructionExplicit: explicitCustom);

        string sanitized = mode == OutputMode.Direct
            ? safeRaw
            : MarkdownSanitizer.StripAIDashes(
                MarkdownSanitizer.SanitizeOutput(safeRaw, allowMarkdownStars: allowStars));

        string artifactFree = ResponseParser.StripJSONArtifactsIfNeeded(sanitized, allowMarkdownStars: allowStars).Trim();
        return mode == OutputMode.Direct
            ? artifactFree
            : DeterministicTextCleaner.StripUnmentionedDictionaryDump(
                artifactFree,
                safeSource,
                dictionaryTerms);
    }
}
