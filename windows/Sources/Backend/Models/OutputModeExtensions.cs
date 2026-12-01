namespace Svaram.Models;

/// <summary>Provides raw values, display copy, groupings, and default instructions for <see cref="OutputMode"/>.</summary>
public static class OutputModeExtensions
{
    /// <summary>Gets all output modes in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<OutputMode> AllCases { get; } =
    [
        OutputMode.Direct,
        OutputMode.SmartContextual,
        OutputMode.StructuredPrompt,
        OutputMode.Polish,
        OutputMode.KeyPoints,
        OutputMode.Formal,
        OutputMode.ShortForm,
        OutputMode.LongForm,
    ];

    /// <summary>Gets the modes displayed directly in the primary mode picker.</summary>
    public static IReadOnlyList<OutputMode> PrimaryPickerModes { get; } =
    [
        OutputMode.SmartContextual,
        OutputMode.Direct,
        OutputMode.Polish,
        OutputMode.StructuredPrompt,
    ];

    /// <summary>Gets the secondary modes displayed under the More picker group.</summary>
    public static IReadOnlyList<OutputMode> MorePickerModes { get; } =
    [
        OutputMode.KeyPoints,
        OutputMode.Formal,
        OutputMode.ShortForm,
        OutputMode.LongForm,
    ];

    /// <summary>Parses a persisted Swift raw value string into an <see cref="OutputMode"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out OutputMode mode)
    {
        switch (rawValue)
        {
            case "direct":
                mode = OutputMode.Direct;
                return true;
            case "smart_contextual":
                mode = OutputMode.SmartContextual;
                return true;
            case "structured_prompt":
                mode = OutputMode.StructuredPrompt;
                return true;
            case "polish":
                mode = OutputMode.Polish;
                return true;
            case "key_points":
                mode = OutputMode.KeyPoints;
                return true;
            case "formal":
                mode = OutputMode.Formal;
                return true;
            case "short":
                mode = OutputMode.ShortForm;
                return true;
            case "long":
                mode = OutputMode.LongForm;
                return true;
            default:
                mode = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the mode.</summary>
    public static string ToRawValue(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "direct",
        OutputMode.SmartContextual => "smart_contextual",
        OutputMode.StructuredPrompt => "structured_prompt",
        OutputMode.Polish => "polish",
        OutputMode.KeyPoints => "key_points",
        OutputMode.Formal => "formal",
        OutputMode.ShortForm => "short",
        OutputMode.LongForm => "long",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this OutputMode mode) => mode.ToRawValue();

    /// <summary>Returns the full display title for the mode.</summary>
    public static string GetTitle(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Direct Transcript",
        OutputMode.SmartContextual => "Smart Contextual",
        OutputMode.StructuredPrompt => "Structured Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key Points",
        OutputMode.Formal => "Formal",
        OutputMode.ShortForm => "Short",
        OutputMode.LongForm => "Long",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the compact label used in tight mode selectors.</summary>
    public static string GetShortLabel(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Direct",
        OutputMode.SmartContextual => "Smart",
        OutputMode.StructuredPrompt => "Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key Points",
        OutputMode.Formal => "Formal",
        OutputMode.ShortForm => "Short",
        OutputMode.LongForm => "Long",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the macOS SF Symbol icon identifier for parity fixtures.</summary>
    public static string GetIconName(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "waveform",
        OutputMode.SmartContextual => "sparkles",
        OutputMode.StructuredPrompt => "sparkles.rectangle.stack.fill",
        OutputMode.Polish => "wand.and.stars",
        OutputMode.KeyPoints => "list.bullet.indent",
        OutputMode.Formal => "briefcase.fill",
        OutputMode.ShortForm => "arrow.down.right.and.arrow.up.left",
        OutputMode.LongForm => "text.alignleft",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the cross-platform Svaram icon name for the mode.</summary>
    public static string GetSvaramIconName(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "waveform",
        OutputMode.SmartContextual => "compass",
        OutputMode.StructuredPrompt => "terminal",
        OutputMode.Polish => "feather",
        OutputMode.KeyPoints => "list",
        OutputMode.Formal => "briefcase",
        OutputMode.ShortForm => "compress",
        OutputMode.LongForm => "expand",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns whether the mode offers more than one selectable style preset.</summary>
    public static bool HasSubPresets(this OutputMode mode) =>
        ModeStylePreset.PresetsFor(mode).Count > 1;

    /// <summary>Returns the plain-language description shown under the mode picker.</summary>
    public static string GetPickerDescription(this OutputMode mode) => mode switch
    {
        OutputMode.SmartContextual => "Shapes your words for the app you are in: a prompt in AI tools, a message in chat, an email in Mail.",
        OutputMode.Direct => "Types exactly what you said, with punctuation and no rewriting.",
        OutputMode.Polish => "Removes filler words and stutters, fixes self-corrections, and tightens your sentences.",
        OutputMode.StructuredPrompt => "Turns what you say into a clear prompt with the goal, constraints and checks.",
        OutputMode.KeyPoints => "Condenses what you say into short bullet points with the key details and actions.",
        OutputMode.Formal => "Rewrites your words as clear, professional prose.",
        OutputMode.ShortForm => "Says the same thing in fewer words, keeping numbers and names exact.",
        OutputMode.LongForm => "Expands your words into a fuller, structured write-up of what you raised.",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the mode picker description tailored for Studio when Smart Contextual is active.</summary>
    public static string GetStudioPickerDescription(this OutputMode mode) => mode == OutputMode.SmartContextual
        ? "Say what you want, like \"write an email to Priya\" or \"make this a prompt\". Otherwise it cleans up your words."
        : mode.GetPickerDescription();

    /// <summary>Returns the short summary copy for the mode.</summary>
    public static string GetSummary(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Pastes exactly what you said, with no rewriting, for the fastest result.",
        OutputMode.SmartContextual => "Formats your words for the app you are in, or for what you ask for.",
        OutputMode.StructuredPrompt => "Turns what you say into a clear prompt for an AI tool: short for simple asks, with sections for bigger ones.",
        OutputMode.Polish => "Removes filler words and stutters, fixes self-corrections, and tightens your sentences.",
        OutputMode.KeyPoints => "Turns what you say into short bullet points, keeping names, numbers and actions.",
        OutputMode.Formal => "Rewrites your words as clear, professional prose.",
        OutputMode.ShortForm => "Says the same thing in fewer words, keeping numbers and names exact.",
        OutputMode.LongForm => "Expands your words into a fuller write-up, using only what you said.",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the floating pill status label while processing this mode.</summary>
    public static string GetProcessingStatusText(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Transcribing audio",
        OutputMode.SmartContextual => "Formatting for context",
        OutputMode.StructuredPrompt => "Structuring prompt",
        OutputMode.Polish => "Polishing text",
        OutputMode.KeyPoints => "Extracting key points",
        OutputMode.Formal => "Formalizing tone",
        OutputMode.ShortForm => "Condensing text",
        OutputMode.LongForm => "Expanding text",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the floating pill status label after pasting output.</summary>
    public static string GetCompletedStatusText(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Transcript pasted",
        OutputMode.SmartContextual => "Adapted and pasted",
        OutputMode.StructuredPrompt => "Prompt pasted",
        OutputMode.Polish => "Polished and pasted",
        OutputMode.KeyPoints => "Key points pasted",
        OutputMode.Formal => "Formal text pasted",
        OutputMode.ShortForm => "Summary pasted",
        OutputMode.LongForm => "Expanded text pasted",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the floating pill status label when output is copied to the clipboard.</summary>
    public static string GetCopiedStatusText(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Transcript copied",
        OutputMode.SmartContextual => "Adapted and copied",
        OutputMode.StructuredPrompt => "Prompt copied",
        OutputMode.Polish => "Polished and copied",
        OutputMode.KeyPoints => "Key points copied",
        OutputMode.Formal => "Formal text copied",
        OutputMode.ShortForm => "Summary copied",
        OutputMode.LongForm => "Expanded text copied",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>Returns the built-in default system instruction for the mode.</summary>
    public static string GetDefaultSystemInstruction(this OutputMode mode) => LineEndings.NormalizeToLf(mode switch
    {
        OutputMode.SmartContextual => """
            Choose the leanest effective conversion technique (Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, Executive Email, Structured Notes, or Polished Speech), resolve self-corrections, keep <target_context> symbols exact, omit Role: boilerplate unless warranted, emit zero markdown stars (`*`/`**`), and return ONLY JSON with keys "decision", "original_transcript", and "formatted_text".
            """,
        OutputMode.Direct => """
            Output the accurate spoken transcript directly without polishing or modifications.
            """,
        OutputMode.StructuredPrompt => """
            Convert speech into a grounded, execution-ready AI prompt matched to complexity:
            1. Simple asks/commands: crisp direct prose without headers.
            2. Multi-constraint specs: plain labels (`Objective:`, `Constraints:`, `-` bullets, `Verification:`) holding only what was said; omit a label when nothing was said for it. Add `Role: Work as ...` ONLY when explicitly spoken or warranted by deep specialist/architecture scope; writing, summary and everyday tasks never get `Role:`.
            3. `Verification:`, `Tone:` and focus items appear only when the speaker described them; keep the speaker's wording for constraints ("don't sound cheesy" -> "Don't sound cheesy") and never add experience, facts or checks.
            4. Resolve self-corrections, keep explicit negative constraints ("do NOT...") and exact versions/numbers, ground deictics/casing in <target_context>, use `-` bullets, and emit zero `*` or `**` stars unless requested. Output ONLY the prompt.
            """,
        OutputMode.Polish => """
            Clean speech into natural, clear paste-ready prose in the speaker's own words and voice, keeping every concrete detail:
            1. Never leave a correction phrase ("no wait", "actually no", "sorry") in the output. Drop fillers, verbal tics and stutters (um, uh, like, you know, basically, I mean, a leading "okay so" or "so", "I want to say that"); for a self-correction keep only the corrected version ("it timed out, no wait, it returned a 500" -> "it returned a 500").
            2. Fix grammar/punctuation and recover <target_context>/dictionary casing; keep the speaker's content words ("way faster" stays "way faster") and add no fluff, buzzwords or facts.
            3. Keep sentences as prose; use `-` bullets only when the speaker lists three or more separate items (zero `*`/`**` stars unless requested). Output ONLY polished text.
            """,
        OutputMode.KeyPoints => """
            Distill speech into scannable, high-signal points grouped logically:
            1. Format lines as `• Topic: <concise takeaway>` preserving <target_context> symbols, owners, dates, numbers, and non-goals.
            2. Resolve self-corrections, omit filler or fabricated points, and avoid `*`/`**` markdown stars. Output ONLY the bullet list.
            """,
        OutputMode.Formal => """
            Rewrite speech into clear, courteous professional prose for leadership, stakeholders, or clients:
            1. Preserve every commitment, date, metric, and technical detail without embellishing it ("a dry run step" stays a dry run step, no "successfully" or "inadvertently"); keep the speaker's number units ("two lakh" -> "2 lakh", never "200,000"); include `Subject:` only if indicated.
            2. When the speaker says "tell X", "let X know" or "inform X that ...", write that message to X directly instead of relaying the instruction.
            3. Raise the register: drop fillers and casual words ("like two weeks" -> "about two weeks", "super keen" -> "very keen", "till then" -> "until then", "sorry about that" -> "Sorry for the delay."), turn "Hey Arjun" into "Hi Arjun," on its own line and "can you" into "could you please". State news plainly ("we can't make the deadline" -> "We won't be able to meet the deadline"); no boilerplate openers or closers.
            4. Respect any spoken role/viewpoint ("reply as..."); never add facts, reasons, buzzwords, greetings, sign-offs or placeholders such as `[Your Name]` that were not spoken; zero `*`/`**` markdown stars. Output ONLY the message.
            """,
        OutputMode.ShortForm => """
            Compress speech into its densest crisp form retaining 100% of core intent, actions, constraints, deadlines, and exact <target_context> symbols. Resolve self-corrections, zero `*`/`**` stars, output ONLY condensed text.
            """,
        OutputMode.LongForm => """
            Expand brief spoken points into a fuller, well-structured write-up using only what the speaker said:
            1. Give each point one to three complete sentences that spell out what it means in practice (implications that follow directly from the words are fine), in short paragraphs or labelled sections rather than one-line bullets, ordered logically.
            2. Add nothing new: no rationale, benefits, edge cases, next steps, metrics, dates, greetings, `Subject:` lines, sign-offs or app names that were not spoken, and no claims about status, testing, quality or plans ("80% done" never becomes "implemented and tested" or "on track").
            3. Every sentence must trace back to a spoken point: restate and clarify, never interpret or sell, and never describe effects or feelings (fatigue, progress, consistency, convenience) the speaker did not mention. Output ONLY the expanded text.
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    });
}
