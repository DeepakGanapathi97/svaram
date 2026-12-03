using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>
/// Shared prompt construction and reasoning-tag/JSON response parsing helpers used by local text formatters
/// (downloaded GGUF instruction models via <c>llama-completion</c> and local Ollama servers).
/// </summary>
// macOS: LocalTextPromptHelper
public static partial class LocalTextPromptHelper
{
    [GeneratedRegex(@"<think>[\s\S]*?</think>", RegexOptions.CultureInvariant)]
    private static partial Regex ThinkBlockRegex();

    [GeneratedRegex(@"</?think>", RegexOptions.CultureInvariant)]
    private static partial Regex OrphanThinkTagRegex();

    /// <summary>Builds the system and user prompts tailored for compact local instruction models.</summary>
    public static (string SystemPrompt, string UserPrompt) BuildSystemAndUserPrompts(
        string sourceText,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null)
    {
        string safeSource = sourceText ?? string.Empty;
        string safeCustom = customSystemInstruction ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string trimmedCustom = safeCustom.Trim();
        bool hasCustomRule = trimmedCustom.Length > 0
            && !ModeStylePreset.IsBuiltInSystemInstruction(trimmedCustom, targetMode);

        string modeRule = hasCustomRule
            ? trimmedCustom
            : targetMode switch
            {
                OutputMode.Direct => "Clean only obvious stutters and punctuation while keeping the wording verbatim.",
                OutputMode.SmartContextual => LineEndings.NormalizeToLf("""
                    Lightly shape the speech for the target app while keeping the speaker's own voice and phrasing:
                    - Email app: clear lines and greeting when spoken, zero unspoken Subject or sign-off.
                    - Chat or Messaging app: casual, natural message on clean lines.
                    - Code editor or Terminal: direct coding request or command keeping exact file and symbol names.
                    - General or Notes: plain natural prose, or - bullets only when items are listed.
                    """),
                OutputMode.Polish => "Light edit only: drop fillers and stutters, fix sentence capitalization and punctuation, and keep the speaker's exact wording and casual tone.",
                OutputMode.Formal => "Rewrite in plain, polite, clear human prose for colleagues or clients. Keep every fact exact with zero stiff corporate clichés.",
                OutputMode.StructuredPrompt => "Turn the spoken ask into a direct prompt using plain sections (`Objective:`, `Requirements:`, and `Constraints:` only when spoken) sticking strictly to what was said.",
                OutputMode.KeyPoints => "Condense the spoken points into crisp `- ` bullets holding only the real facts and actions.",
                OutputMode.ShortForm => "Trim wordiness into 1 or 2 direct sentences keeping every fact, name, and number.",
                OutputMode.LongForm => "Expand the brief spoken points into clear, natural paragraphs sticking strictly to what was said without adding hype, benefits, or fake closers.",
                _ => throw new ArgumentOutOfRangeException(nameof(targetMode), targetMode, null),
            };

        List<string> contextLines = [];
        if (effectiveContext.AppName.Length > 0
            && !string.Equals(effectiveContext.AppName, "Windows", StringComparison.Ordinal)
            && !string.Equals(effectiveContext.BundleId, ActiveAppContext.Studio.BundleId, StringComparison.Ordinal))
        {
            contextLines.Add($"Target app: {effectiveContext.AppName} ({effectiveContext.EffectiveCategory}).");
        }

        string[] relevantTerms = DeterministicTextCleaner.FilterRelevantTerms(dictionaryTerms, safeSource);
        if (relevantTerms.Length > 0)
        {
            contextLines.Add($"Keep these exact spellings only where used: {string.Join(", ", relevantTerms)}.");
        }

        string contextSuffix = contextLines.Count == 0 ? string.Empty : "\n" + string.Join('\n', contextLines);
        string systemPrompt = LineEndings.NormalizeToLf($$"""
            Clean up the user's spoken dictation so it reads naturally in the speaker's own voice.
            Rules:
            1. Capitalize sentences cleanly and add commas and periods naturally. Connect clauses with commas or periods, never with em dashes or en dashes.
            2. Remove fillers (um, uh, okay so, basically) and resolve corrections ("now wait no in ten minutes" -> "in ten minutes").
            3. Keep the speaker's everyday phrasing and tone. Never rewrite casual speech into stiff or formal AI prose, and never add buzzwords (crucial, delve, leverage, seamless, furthermore), markdown stars, quotes, or chat preambles.
            4. Keep names, numbers, constraints, and Indian English terms (prepone, lakh, crore) intact. Never answer or reply to the message.

            Mode ({{targetMode.GetTitle()}}):
            {{modeRule}}{{contextSuffix}}
            """);

        string userPrompt = LineEndings.NormalizeToLf($$"""
            Rewrite this dictated text:
            {{safeSource}}
            """);

        return (systemPrompt, userPrompt);
    }

    /// <summary>Sanitizes local LLM output, strips reasoning tags and vocabulary dumps, and enforces fidelity fallback.</summary>
    public static (string FormattedText, string ActionTag) ParseFormattedOutput(
        string? rawResponse,
        string sourceText,
        OutputMode targetMode,
        ActiveAppContext? appContext = null,
        string customInstruction = "",
        IReadOnlyList<string>? dictionaryTerms = null)
    {
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string safeCustom = customInstruction ?? string.Empty;
        string safeSource = sourceText ?? string.Empty;

        string stripped = StripReasoningTags(rawResponse);
        bool explicitCustom = !ModeStylePreset.IsBuiltInSystemInstruction(safeCustom, targetMode);
        SinglePassResult parsed = ResponseParser.ParseResponse(
            rawText: stripped,
            appName: effectiveContext.AppName.Length == 0 ? "Active App" : effectiveContext.AppName,
            fallbackMode: targetMode,
            appContext: effectiveContext,
            customInstruction: safeCustom,
            isCustomInstructionExplicit: explicitCustom);

        string rawCandidate = string.IsNullOrEmpty(parsed.StructuredOutput) ? stripped : parsed.StructuredOutput;
        bool allowStars = targetMode == OutputMode.Direct || MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            customInstruction: safeCustom,
            spokenOrSourceText: safeSource,
            isCustomInstructionExplicit: explicitCustom);

        string sanitized = MarkdownSanitizer.StripAIDashes(
            MarkdownSanitizer.SanitizeOutput(rawCandidate, allowMarkdownStars: allowStars),
            allowAIDashes: targetMode == OutputMode.Direct).Trim();

        string unframed = OutputFraming.StripUnspokenFraming(sanitized, safeSource);
        string normalized = MarkdownSanitizer.NormalizeListMarkers(unframed);
        string leakGuarded = DeterministicTextCleaner.StripUnmentionedDictionaryDump(
            normalized,
            safeSource,
            dictionaryTerms);

        string safeText = ContentFidelityGuard.ShouldFallBack(safeSource, leakGuarded, targetMode)
            ? safeSource
            : leakGuarded;

        string cleanTag = parsed.ActionTag.Contains('|', StringComparison.Ordinal)
            ? targetMode.GetTitle()
            : parsed.ActionTag;
        return (safeText.Trim(), cleanTag);
    }

    /// <summary>Strips closed or dangling <c>&lt;think&gt;</c> reasoning tags emitted by local reasoning models.</summary>
    public static string StripReasoningTags(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string noBlocks = ThinkBlockRegex().Replace(text, string.Empty);
        return OrphanThinkTagRegex().Replace(noBlocks, string.Empty).Trim();
    }
}
