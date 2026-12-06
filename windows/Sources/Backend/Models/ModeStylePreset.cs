using System.Text.Json.Serialization;

namespace Svaram.Models;

/// <summary>Represents a selectable style preset for an <see cref="OutputMode"/>.</summary>
public sealed record ModeStylePreset(
    string Id,
    string Title,
    string Badge,
    string Subtitle,
    string PreviewExample,
    string SystemInstruction)
{
    /// <summary>Gets the stable identifier of the preset.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(Id ?? string.Empty);

    /// <summary>Gets the display title of the preset.</summary>
    [JsonPropertyName("title")]
    public string Title { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(Title ?? string.Empty);

    /// <summary>Gets the short badge label of the preset.</summary>
    [JsonPropertyName("badge")]
    public string Badge { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(Badge ?? string.Empty);

    /// <summary>Gets the explanatory subtitle of the preset.</summary>
    [JsonPropertyName("subtitle")]
    public string Subtitle { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(Subtitle ?? string.Empty);

    /// <summary>Gets the preview example snippet of the preset.</summary>
    [JsonPropertyName("previewExample")]
    public string PreviewExample { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(PreviewExample ?? string.Empty);

    /// <summary>Gets the system instruction prompt sent when this preset is active.</summary>
    [JsonPropertyName("systemInstruction")]
    public string SystemInstruction { get; init => field = LineEndings.NormalizeToLf(value ?? string.Empty); } =
        LineEndings.NormalizeToLf(SystemInstruction ?? string.Empty);
    private static readonly IReadOnlyList<ModeStylePreset> SmartContextualPresets =
    [
        new ModeStylePreset(
            Id: "smart_auto",
            Title: "Smart Contextual",
            Badge: "Recommended",
            Subtitle: "Formats your words for the app you are in: a prompt in AI tools, a message in chat, an email in Mail. Say what you want, like \"write an email\", and it does that instead.",
            PreviewExample: "A quick question stays a short sentence; a detailed request gets clear sections.",
            SystemInstruction: OutputMode.SmartContextual.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> DirectPresets =
    [
        new ModeStylePreset(
            Id: "verbatim",
            Title: "Direct Transcript",
            Badge: "No Rewriting",
            Subtitle: "Pastes exactly what you said, with no rewriting, for the fastest result.",
            PreviewExample: "I'm just testing how fast this transcription is.",
            SystemInstruction: OutputMode.Direct.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> StructuredPromptPresets =
        PromptStructurePresetExtensions.AllCases
            .Select(preset => new ModeStylePreset(
                Id: preset.ToRawValue(),
                Title: preset.GetTitle(),
                Badge: preset.GetBadge(),
                Subtitle: preset.GetSubtitle(),
                PreviewExample: preset.GetPreviewExample(),
                SystemInstruction: preset.GetSystemInstruction()))
            .ToArray();

    private static readonly IReadOnlyList<ModeStylePreset> PolishPresets =
    [
        new ModeStylePreset(
            Id: "balanced",
            Title: "Balanced Polish (Grammar & Flow)",
            Badge: "Default",
            Subtitle: "Fixes grammar, removes filler words ('um', 'ah', 'like'), eliminates repeated words and stutter, and improves flow.",
            PreviewExample: "I think we should review the PR today. Let's make sure the tests pass before merging to main.",
            SystemInstruction: OutputMode.Polish.GetDefaultSystemInstruction()),
        new ModeStylePreset(
            Id: "light_touch",
            Title: "Light Touch (Punctuation & Stutter Fix)",
            Badge: "Authentic",
            Subtitle: "Keeps your exact spoken phrasing; fixes punctuation, capitalization, and eliminates repeated words or obvious stutter.",
            PreviewExample: "I think we should review the PR today, and make sure the tests pass before merging to main.",
            SystemInstruction: """
                Light-touch edit: fix punctuation, capitalization, and stutter repeats while keeping the speaker's exact words and sentence flow. Recover <target_context>/dictionary casing; zero `*`/`**` stars. Output ONLY text.
                """),
        new ModeStylePreset(
            Id: "crisp_direct",
            Title: "Crisp & Direct (Punchy Editorial)",
            Badge: "Punchy",
            Subtitle: "Eliminates redundancy, trims excess words, and makes sentences sharp, punchy, and direct.",
            PreviewExample: "Let's review the PR today and verify all tests pass before merging to main.",
            SystemInstruction: """
                Convert speech into tight, active, punchy prose: resolve self-corrections, trim redundancy and vague qualifiers, keep exact metrics and <target_context> identifiers, and emit zero `*`/`**` stars. Output ONLY edited text.
                """),
        new ModeStylePreset(
            Id: "custom_template",
            Title: "Custom Polish Template",
            Badge: "Custom",
            Subtitle: "Use your own custom system instructions for Polish mode below.",
            PreviewExample: "Uses your custom instructions defined in the editor below.",
            SystemInstruction: OutputMode.Polish.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> KeyPointsPresets =
    [
        new ModeStylePreset(
            Id: "bold_topics",
            Title: "Actionable Topic Bullets",
            Badge: "Default",
            Subtitle: "Formats spoken thoughts into crisp topic-labeled bullets without markdown stars.",
            PreviewExample: "• PR Review: Conduct review today before end of sprint.\n• Verification: Confirm all unit tests pass before merge.",
            SystemInstruction: OutputMode.KeyPoints.GetDefaultSystemInstruction()),
        new ModeStylePreset(
            Id: "simple_checklist",
            Title: "Clean Unordered Checklist",
            Badge: "Checklist",
            Subtitle: "Clean bulleted list without topic prefixes or stars, ready to paste into task trackers.",
            PreviewExample: "• Review pull request today\n• Confirm unit tests pass before merging to main",
            SystemInstruction: """
                Extract actionable items into a clean `• Item description` checklist without topic prefixes or `*`/`**` stars. Resolve self-corrections and keep exact <target_context> symbols. Output ONLY the list.
                """),
        new ModeStylePreset(
            Id: "numbered_steps",
            Title: "Prioritized Numbered Steps",
            Badge: "Sequential",
            Subtitle: "Organizes spoken ideas into sequential numbered action items.",
            PreviewExample: "1. Review pull request today\n2. Run test suites to verify pass\n3. Merge branch to main",
            SystemInstruction: """
                Organize speech into dependency-ordered numbered action steps (`1.`, `2.`, `3.`) using crisp action verbs and exact <target_context> names. Resolve self-corrections; zero `*`/`**` stars. Output ONLY the list.
                """),
        new ModeStylePreset(
            Id: "custom_template",
            Title: "Custom Key Points Template",
            Badge: "Custom",
            Subtitle: "Use your own custom system instructions for Key Points mode below.",
            PreviewExample: "Uses your custom instructions defined in the editor below.",
            SystemInstruction: OutputMode.KeyPoints.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> FormalPresets =
    [
        new ModeStylePreset(
            Id: "executive",
            Title: "Executive & Professional",
            Badge: "Default",
            Subtitle: "Refined business communication suitable for leadership, stakeholders, or clients.",
            PreviewExample: "We should conduct a comprehensive review of the pull request today to ensure all test suites pass prior to merging into main.",
            SystemInstruction: OutputMode.Formal.GetDefaultSystemInstruction()),
        new ModeStylePreset(
            Id: "diplomatic",
            Title: "Diplomatic & Warm",
            Badge: "Collaborative",
            Subtitle: "Courteous, constructive phrasing for team feedback or sensitive discussions.",
            PreviewExample: "When you have a moment today, please review the pull request so we can ensure our tests are green before merging.",
            SystemInstruction: """
                Rewrite speech into warm, constructive professional prose: soften blunt edges without obscuring decisions, keep every commitment/constraint, respect spoken stances ("reply as..."), keep <target_context> casing, and avoid buzzwords or `*`/`**` stars. Output ONLY text.
                """),
        new ModeStylePreset(
            Id: "technical",
            Title: "Technical & Academic",
            Badge: "Rigorous",
            Subtitle: "Objective, technically precise terminology without colloquialisms or fluff.",
            PreviewExample: "Execute code review on the active pull request to validate test suite coverage prior to integration into main.",
            SystemInstruction: """
                Rewrite speech into objective, technically precise prose: strip colloquialisms and fluff, keep quantitative constraints, edge cases, and <target_context> API casing exact, never invent metrics, and avoid `*`/`**` stars. Output ONLY text.
                """),
        new ModeStylePreset(
            Id: "custom_template",
            Title: "Custom Formal Template",
            Badge: "Custom",
            Subtitle: "Use your own custom system instructions for Formal mode below.",
            PreviewExample: "Uses your custom instructions defined in the editor below.",
            SystemInstruction: OutputMode.Formal.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> ShortPresets =
    [
        new ModeStylePreset(
            Id: "ultra_concise",
            Title: "Ultra-Concise Summary (1–2 Sentences)",
            Badge: "Default",
            Subtitle: "Compresses spoken thoughts into 1 or 2 high-impact, actionable sentences.",
            PreviewExample: "Review the PR today and verify all tests pass before merging.",
            SystemInstruction: OutputMode.ShortForm.GetDefaultSystemInstruction()),
        new ModeStylePreset(
            Id: "single_paragraph",
            Title: "Single Compact Paragraph",
            Badge: "Brief",
            Subtitle: "A single cohesive paragraph under 40 words retaining essential context.",
            PreviewExample: "Please review the pull request today. Ensure all automated tests pass successfully before merging into main.",
            SystemInstruction: """
                Distill speech into a single cohesive paragraph under 40 words preserving every deadline, constraint, decision, and <target_context> identifier. Resolve self-corrections; zero `*`/`**` stars. Output ONLY the paragraph.
                """),
        new ModeStylePreset(
            Id: "custom_template",
            Title: "Custom Short Template",
            Badge: "Custom",
            Subtitle: "Use your own custom system instructions for Short mode below.",
            PreviewExample: "Uses your custom instructions defined in the editor below.",
            SystemInstruction: OutputMode.ShortForm.GetDefaultSystemInstruction()),
    ];

    private static readonly IReadOnlyList<ModeStylePreset> LongPresets =
    [
        new ModeStylePreset(
            Id: "comprehensive",
            Title: "Comprehensive Breakdown",
            Badge: "Default",
            Subtitle: "Fully elaborates all spoken concepts with background context and logical transitions.",
            PreviewExample: "In order to maintain code health and reliability, our team should schedule a dedicated code review for the latest pull request today. It is essential that all automated unit and integration tests are verified...",
            SystemInstruction: OutputMode.LongForm.GetDefaultSystemInstruction()),
        new ModeStylePreset(
            Id: "narrative_essay",
            Title: "Narrative Essay",
            Badge: "Narrative",
            Subtitle: "Flowing prose connecting concepts with descriptive context and cohesive transitions.",
            PreviewExample: "As we approach the end of the sprint, reviewing our active pull request becomes a top priority...",
            SystemInstruction: """
                Expand speech into cohesive narrative prose with smooth transitions grounded strictly in spoken points and <target_context>. Resolve self-corrections, keep exact terms, never fabricate facts, zero `*`/`**` stars. Output ONLY the narrative.
                """),
        new ModeStylePreset(
            Id: "custom_template",
            Title: "Custom Long Template",
            Badge: "Custom",
            Subtitle: "Use your own custom system instructions for Long mode below.",
            PreviewExample: "Uses your custom instructions defined in the editor below.",
            SystemInstruction: OutputMode.LongForm.GetDefaultSystemInstruction()),
    ];

    /// <summary>Returns the concise label of a style preset before any parenthetical detail.</summary>
    public static string ShortTitle(string? presetTitle)
    {
        if (string.IsNullOrWhiteSpace(presetTitle))
        {
            return string.Empty;
        }

        int parenIndex = presetTitle.IndexOf('(', StringComparison.Ordinal);
        string beforeParen = parenIndex >= 0 ? presetTitle[..parenIndex] : presetTitle;
        return beforeParen.Trim();
    }

    /// <summary>Formats a non-redundant mode and preset display title.</summary>
    public static string CombinedDisplayTitle(string modeLabel, string modeFullTitle, string? presetTitle)
    {
        string safeLabel = modeLabel ?? string.Empty;
        string safeFullTitle = modeFullTitle ?? string.Empty;
        string cleanPreset = ShortTitle(presetTitle);

        if (cleanPreset.Length == 0)
        {
            return safeLabel;
        }

        if (cleanPreset.Equals(safeLabel, StringComparison.OrdinalIgnoreCase)
            || cleanPreset.Equals(safeFullTitle, StringComparison.OrdinalIgnoreCase))
        {
            return safeFullTitle;
        }

        return $"{safeLabel} · {cleanPreset}";
    }

    /// <summary>Returns whether an instruction matches a built-in instruction or is empty for the mode.</summary>
    public static bool IsBuiltInSystemInstruction(string instruction, OutputMode mode)
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            return true;
        }

        string trimmed = instruction.Trim();
        if (string.Equals(trimmed, mode.GetDefaultSystemInstruction().Trim(), StringComparison.Ordinal))
        {
            return true;
        }

        IReadOnlyList<ModeStylePreset> presets = PresetsFor(mode);
        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].SystemInstruction.Trim(), trimmed, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the ordered list of built-in presets for the given output mode.</summary>
    public static IReadOnlyList<ModeStylePreset> PresetsFor(OutputMode mode) => mode switch
    {
        OutputMode.SmartContextual => SmartContextualPresets,
        OutputMode.Direct => DirectPresets,
        OutputMode.StructuredPrompt => StructuredPromptPresets,
        OutputMode.Polish => PolishPresets,
        OutputMode.KeyPoints => KeyPointsPresets,
        OutputMode.Formal => FormalPresets,
        OutputMode.ShortForm => ShortPresets,
        OutputMode.LongForm => LongPresets,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };
}
