namespace Svaram.Models;

/// <summary>Provides raw values, titles, previews, and instructions for <see cref="PromptStructurePreset"/>.</summary>
public static class PromptStructurePresetExtensions
{
    /// <summary>Gets all prompt structure presets in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<PromptStructurePreset> AllCases { get; } =
    [
        PromptStructurePreset.StandardSpec,
        PromptStructurePreset.DirectNoHeaders,
        PromptStructurePreset.RoleTaskConstraints,
        PromptStructurePreset.FullTechnicalSpec,
        PromptStructurePreset.CustomTemplate,
    ];

    /// <summary>Parses a persisted Swift raw value string into a <see cref="PromptStructurePreset"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out PromptStructurePreset preset)
    {
        switch (rawValue)
        {
            case "standard_spec":
                preset = PromptStructurePreset.StandardSpec;
                return true;
            case "direct_no_headers":
                preset = PromptStructurePreset.DirectNoHeaders;
                return true;
            case "role_task_constraints":
                preset = PromptStructurePreset.RoleTaskConstraints;
                return true;
            case "full_technical_spec":
                preset = PromptStructurePreset.FullTechnicalSpec;
                return true;
            case "custom_template":
                preset = PromptStructurePreset.CustomTemplate;
                return true;
            default:
                preset = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the preset.</summary>
    public static string ToRawValue(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "standard_spec",
        PromptStructurePreset.DirectNoHeaders => "direct_no_headers",
        PromptStructurePreset.RoleTaskConstraints => "role_task_constraints",
        PromptStructurePreset.FullTechnicalSpec => "full_technical_spec",
        PromptStructurePreset.CustomTemplate => "custom_template",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this PromptStructurePreset preset) => preset.ToRawValue();

    /// <summary>Returns the display title for the preset.</summary>
    public static string GetTitle(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Adaptive Spec (Goal • Constraints • Done • Selective Role)",
        PromptStructurePreset.DirectNoHeaders => "Direct Prompt (Zero Headers)",
        PromptStructurePreset.RoleTaskConstraints => "Explicit Persona (Work as User / Expert)",
        PromptStructurePreset.FullTechnicalSpec => "Deep Engineering Spec (Context • Plan • Verification)",
        PromptStructurePreset.CustomTemplate => "Custom Prompt Structure",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    };

    /// <summary>Returns the short badge text for the preset.</summary>
    public static string GetBadge(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Default",
        PromptStructurePreset.DirectNoHeaders => "Clean Prose",
        PromptStructurePreset.RoleTaskConstraints => "Persona",
        PromptStructurePreset.FullTechnicalSpec => "Deep Spec",
        PromptStructurePreset.CustomTemplate => "Custom",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    };

    /// <summary>Returns the descriptive subtitle for the preset.</summary>
    public static string GetSubtitle(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Simple asks become one clear sentence; bigger tasks get the goal, the limits and how to check the result.",
        PromptStructurePreset.DirectNoHeaders => "A clear prompt written as plain sentences, with no headings.",
        PromptStructurePreset.RoleTaskConstraints => "Starts by telling the AI who to act as, then gives the task, the limits and how to check the result.",
        PromptStructurePreset.FullTechnicalSpec => "A detailed brief for coding agents: background, what is out of scope, the steps and the tests to run.",
        PromptStructurePreset.CustomTemplate => "Use your own custom section headings and prompt structuring instructions below.",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    };

    /// <summary>Returns the preview example string for the preset.</summary>
    public static string GetPreviewExample(this PromptStructurePreset preset) => LineEndings.NormalizeToLf(preset switch
    {
        PromptStructurePreset.StandardSpec => "Objective: ...\nConstraints:\n- ...\nVerification: ... (adds Role: only when needed)",
        PromptStructurePreset.DirectNoHeaders => "Update SmartPromptBuilder.swift to infer dynamic agent personas and run swift test to verify...",
        PromptStructurePreset.RoleTaskConstraints => "Role: Work as this user / Staff Security Reviewer\nTask: ...\nContext & Constraints:\n- ...\nVerification & Output: ...",
        PromptStructurePreset.FullTechnicalSpec => "Title: ...\nRole & Stance: ...\nScope & Non-Goals: ...\nImplementation Plan:\n1. ...\nVerification: ...",
        PromptStructurePreset.CustomTemplate => "Uses your custom system instruction defined in the editor below.",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    });

    /// <summary>Returns the system instruction associated with the preset.</summary>
    public static string GetSystemInstruction(this PromptStructurePreset preset) => LineEndings.NormalizeToLf(preset switch
    {
        PromptStructurePreset.StandardSpec => OutputMode.StructuredPrompt.GetDefaultSystemInstruction(),
        PromptStructurePreset.DirectNoHeaders => """
            Convert speech into a sharp, execution-ready prompt in clean prose without category headers (`Objective:`, `Context:`) or markdown `*`/`**` stars (use compact `-` bullets only when listing multiple requirements aids clarity). Resolve self-corrections, keep negative constraints, recover <target_context> casing, and weave any spoken viewpoint naturally into the opening sentence. Output ONLY the prompt.
            """,
        PromptStructurePreset.RoleTaskConstraints => """
            Convert speech into a persona-anchored prompt using plain labels (omit unused):
            Role: Work as <explicitly requested user/perspective from speech + <target_context>, or best-fit domain specialist>
            Task: <concise outcome requested>
            Context & Constraints:
            - <grounded refs, edge cases, non-goals ("do NOT...")>
            Verification & Output: <validation & deliverable format>
            Resolve self-corrections, recover <target_context> casing, never invent facts, zero `*`/`**` stars. Output ONLY the prompt.
            """,
        PromptStructurePreset.FullTechnicalSpec => """
            Convert speech into an execution-grade engineering specification using plain labels:
            Title: <concise title>
            Role & Stance: Work as <calibrated specialist mindset>
            Objective & Grounded Context: <problem, files/symbols from <target_context>, intent>
            Scope & Non-Goals: <constraints and exclusions>
            Requirements & Implementation Plan:
            1. <numbered technical steps preserving every nuance>
            Verification & Acceptance Criteria: <tests, edge cases, definition of done>
            Resolve self-corrections, keep <target_context> casing, zero `*`/`**` stars. Output ONLY the spec.
            """,
        PromptStructurePreset.CustomTemplate => OutputMode.StructuredPrompt.GetDefaultSystemInstruction(),
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    });
}
