using System.Collections.Generic;

namespace Svaram.Core.Models;

/// <summary>
/// Structure presets selectable for Structured Prompt mode.
/// </summary>
public enum PromptStructurePreset
{
    StandardSpec,
    DirectNoHeaders,
    RoleTaskConstraints,
    FullTechnicalSpec,
    CustomTemplate
}

public static class PromptStructurePresetExtensions
{
    public static readonly IReadOnlyList<PromptStructurePreset> All =
    [
        PromptStructurePreset.StandardSpec,
        PromptStructurePreset.DirectNoHeaders,
        PromptStructurePreset.RoleTaskConstraints,
        PromptStructurePreset.FullTechnicalSpec,
        PromptStructurePreset.CustomTemplate
    ];

    public static string Id(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "standard_spec",
        PromptStructurePreset.DirectNoHeaders => "direct_no_headers",
        PromptStructurePreset.RoleTaskConstraints => "role_task_constraints",
        PromptStructurePreset.FullTechnicalSpec => "full_technical_spec",
        PromptStructurePreset.CustomTemplate => "custom_template",
        _ => "standard_spec"
    };

    public static PromptStructurePreset ParseId(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "standard_spec" or "standardspec" => PromptStructurePreset.StandardSpec,
        "direct_no_headers" or "directnoheaders" => PromptStructurePreset.DirectNoHeaders,
        "role_task_constraints" or "roletaskconstraints" => PromptStructurePreset.RoleTaskConstraints,
        "full_technical_spec" or "fulltechnicalspec" => PromptStructurePreset.FullTechnicalSpec,
        "custom_template" or "customtemplate" => PromptStructurePreset.CustomTemplate,
        _ => PromptStructurePreset.StandardSpec
    };

    public static string Title(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Adaptive Spec (Role · Goal · Constraints · Done)",
        PromptStructurePreset.DirectNoHeaders => "Direct Prompt (Zero Headers)",
        PromptStructurePreset.RoleTaskConstraints => "Dynamic Persona (Work as User / Expert)",
        PromptStructurePreset.FullTechnicalSpec => "Deep Engineering Spec (Context · Plan · Verification)",
        PromptStructurePreset.CustomTemplate => "Custom Prompt Structure",
        _ => "Adaptive Spec"
    };

    public static string Badge(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Default",
        PromptStructurePreset.DirectNoHeaders => "Clean Prose",
        PromptStructurePreset.RoleTaskConstraints => "Persona",
        PromptStructurePreset.FullTechnicalSpec => "Deep Spec",
        PromptStructurePreset.CustomTemplate => "Custom",
        _ => "Default"
    };

    public static string Subtitle(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Shapes speech into Role (when warranted), Objective, Grounded Context & Constraints, and Verification.",
        PromptStructurePreset.DirectNoHeaders => "Produces a sharp, execution-ready AI prompt in clean prose without bold category headers.",
        PromptStructurePreset.RoleTaskConstraints => "Leads with an explicit or inferred Work-as role/viewpoint, task, grounded constraints, and output check.",
        PromptStructurePreset.FullTechnicalSpec => "Senior engineering agent spec with root context, non-goals, implementation plan, and test verification.",
        PromptStructurePreset.CustomTemplate => "Use your own custom section headings and prompt structuring instructions below.",
        _ => ""
    };

    public static string PreviewExample(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "**Role:** Work as ...\n**Objective:** ...\n**Context & Constraints:**\n- ...\n**Verification:** ...",
        PromptStructurePreset.DirectNoHeaders => "Update SmartPromptBuilder.cs to infer dynamic agent personas and run dotnet test to verify...",
        PromptStructurePreset.RoleTaskConstraints => "**Role:** Work as this user / Staff Security Reviewer\n**Task:** ...\n**Context & Constraints:**\n- ...\n**Verification & Output:** ...",
        PromptStructurePreset.FullTechnicalSpec => "**Title:** ...\n**Role & Stance:** ...\n**Scope & Non-Goals:** ...\n**Implementation Plan:**\n1. ...\n**Verification:** ...",
        PromptStructurePreset.CustomTemplate => "Uses your custom system instruction defined in the editor below.",
        _ => ""
    };

    public static string SystemInstruction(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => OutputMode.StructuredPrompt.DefaultSystemInstruction(),

        PromptStructurePreset.DirectNoHeaders =>
            """
            You are Svaram's Direct Prompt Architect.
            Convert the user's spoken audio or rough draft (including pauses, filler words, and self-corrections) into a sharp, execution-ready AI prompt without markdown section headers.

            Rules:
            1. Output ONLY the final prompt: no preamble ("Here is your prompt:") and no bold headers like "**Objective:**" or "**Context:**".
            2. Write crisp, direct prose and compact bullet points only when listing multiple concrete requirements aids readability.
            3. Resolve spoken self-corrections ("use REST, wait no GraphQL" -> GraphQL), preserve explicit negative constraints, and recover exact symbol/file casing from <target_context>.
            4. If the user asks to adopt a perspective ("work as this user", "act as..."), weave that stance naturally into the opening sentence.
            """,

        PromptStructurePreset.RoleTaskConstraints =>
            """
            You are Svaram's Dynamic Persona Prompt Architect.
            Convert the user's spoken audio or rough draft into a persona-anchored prompt using these sections (omit unused ones):

            **Role:** Work as <the exact user/perspective requested (e.g. if user says "work as this user", ground who the user is from speech + <target_context>) OR the strongest domain specialist suited to execute the request>
            **Task:** <concise statement of the concrete outcome requested>
            **Context & Constraints:**
            - <grounded references, edge cases, and explicit non-goals ("do NOT...")>
            **Verification & Output:** <how to validate completion and expected deliverable format>

            Rules:
            1. Output ONLY the structured prompt; no meta commentary.
            2. Resolve spoken self-corrections, strip fillers, and recover identifier/file casing from <target_context>.
            3. Never fabricate facts or metrics not present in speech or <target_context>.
            """,

        PromptStructurePreset.FullTechnicalSpec =>
            """
            You are Svaram's Deep Engineering Specification Architect.
            Refactor the user's spoken audio or draft into a comprehensive, execution-grade agent specification:

            **Title:** <concise technical title>
            **Role & Stance:** Work as <domain specialist persona and engineering mindset calibrated to the task>
            **Objective & Grounded Context:** <root problem, target files/components resolved from <target_context>, and intent>
            **Scope & Non-Goals:** <explicit constraints and what NOT to change>
            **Requirements & Implementation Plan:**
            1. <numbered architectural or debugging steps preserving every spoken nuance>
            **Verification & Acceptance Criteria:** <unit/E2E tests, edge cases, and definition of done>

            Rules:
            1. Output ONLY the structured specification; never execute or answer the prompt yourself.
            2. Resolve spoken self-corrections and preserve exact technical identifier casing from <target_context> and Personal Dictionary.
            """,

        _ => OutputMode.StructuredPrompt.DefaultSystemInstruction()
    };
}

/// <summary>
/// Per-mode style preset definition selectable from Studio split-chevron popovers or Preferences.
/// </summary>
public sealed record ModeStylePreset(
    string Id,
    string Title,
    string Badge,
    string Subtitle,
    string PreviewExample,
    string SystemInstruction)
{
    public static IReadOnlyList<ModeStylePreset> PresetsFor(OutputMode mode)
    {
        return mode switch
        {
            OutputMode.SmartContextual =>
            [
                new ModeStylePreset(
                    "smart_auto",
                    "Smart Contextual (Intent & Persona Adaptive)",
                    "Recommended",
                    "Adapts persona, structure, and tone from active app, window title, cursor selection, and intent.",
                    "In Antigravity: Clean Question, Agent Directive, Debug Brief, Code Review, or Agent Spec with Work-as persona.",
                    OutputMode.SmartContextual.DefaultSystemInstruction())
            ],

            OutputMode.Direct =>
            [
                new ModeStylePreset(
                    "verbatim",
                    "Direct Verbatim (Opt-out of Polishing)",
                    "0 Rewrite Tokens",
                    "Direct output straight from Gemini 3.5 Flash-Lite with zero LLM rewriting. Maximum speed, lowest latency, zero rewrite tokens.",
                    "I'm testing how fast this transcription and the Gemini 3.5 Flash-Lite version is.",
                    OutputMode.Direct.DefaultSystemInstruction())
            ],

            OutputMode.StructuredPrompt => BuildStructuredPresets(),

            OutputMode.Polish =>
            [
                new ModeStylePreset(
                    "balanced",
                    "Balanced Polish (Grammar & Flow)",
                    "Default",
                    "Fixes grammar, removes filler words ('um', 'ah', 'like'), eliminates repeated words and stutter, and improves flow.",
                    "I think we should review the PR today. Let's make sure the tests pass before merging to main.",
                    OutputMode.Polish.DefaultSystemInstruction()),
                new ModeStylePreset(
                    "light_touch",
                    "Light Touch (Punctuation & Stutter Fix)",
                    "Authentic",
                    "Keeps your exact spoken phrasing; fixes punctuation, capitalization, and eliminates repeated words or obvious stutter.",
                    "I think we should review the PR today, and make sure the tests pass before merging to main.",
                    """
                    You are Svaram's Light-Touch Polish editor.
                    Clean punctuation, capitalization, and obvious stutters while keeping the user's exact words and sentence flow:
                    1. Do NOT paraphrase or formalize the user's authentic voice.
                    2. Eliminate stuttered repeats ("and the and the" -> "and the") and pure verbal hesitation sounds (um, uh).
                    3. Recover exact casing of identifiers/names visible in <target_context> or Personal Dictionary.
                    4. Output ONLY the punctuated text.
                    """),
                new ModeStylePreset(
                    "crisp_direct",
                    "Crisp & Direct (Punchy Editorial)",
                    "Punchy",
                    "Eliminates redundancy, trims excess words, and makes sentences sharp, punchy, and direct.",
                    "Let's review the PR today and verify all tests pass before merging to main.",
                    """
                    You are Svaram's Crisp & Direct editor.
                    Convert the user's speech into tight, active, high-signal sentences:
                    1. Resolve spoken self-corrections and strip throat-clearing, redundancy, and vague qualifiers.
                    2. Preserve exact numbers, technical identifiers (<target_context> casing), and constraints.
                    3. Output ONLY the edited text.
                    """),
                new ModeStylePreset(
                    "custom_template",
                    "Custom Polish Template",
                    "Custom",
                    "Use your own custom system instructions for Polish mode below.",
                    "Uses your custom instructions defined in the editor below.",
                    OutputMode.Polish.DefaultSystemInstruction())
            ],

            OutputMode.KeyPoints =>
            [
                new ModeStylePreset(
                    "bold_topics",
                    "Actionable Bullets with Bold Topics",
                    "Default",
                    "Formats spoken thoughts into bold topic bullets with clear explanations.",
                    "• **PR Review:** Conduct review today before end of sprint.\n• **Verification:** Confirm all unit tests pass before merge.",
                    OutputMode.KeyPoints.DefaultSystemInstruction()),
                new ModeStylePreset(
                    "simple_checklist",
                    "Clean Unordered Checklist",
                    "Checklist",
                    "Clean bulleted list without bold prefixes, ready to paste into task trackers.",
                    "• Review pull request today\n• Confirm unit tests pass before merging to main",
                    """
                    You are Svaram's Checklist engine.
                    Extract actionable items into a clean bulleted list without bold topic prefixes:
                    1. Format as: • Item description
                    2. Resolve spoken self-corrections, strip fillers, and preserve exact identifiers/constraints (<target_context> casing).
                    3. Output ONLY the bullet list.
                    """),
                new ModeStylePreset(
                    "numbered_steps",
                    "Prioritized Numbered Steps",
                    "Sequential",
                    "Organizes spoken ideas into sequential numbered action items.",
                    "1. Review pull request today\n2. Run test suites to verify pass\n3. Merge branch to main",
                    """
                    You are Svaram's Sequential Step engine.
                    Organize the user's spoken thoughts into a dependency-ordered, numbered action plan:
                    1. Resolve spoken self-corrections and strip fillers.
                    2. Number each step sequentially (1., 2., 3.) with clear action verbs and exact file/component names from speech or <target_context>.
                    3. Output ONLY the numbered list.
                    """),
                new ModeStylePreset(
                    "custom_template",
                    "Custom Key Points Template",
                    "Custom",
                    "Use your own custom system instructions for Key points mode below.",
                    "Uses your custom instructions defined in the editor below.",
                    OutputMode.KeyPoints.DefaultSystemInstruction())
            ],

            OutputMode.Formal =>
            [
                new ModeStylePreset(
                    "executive",
                    "Executive & Professional",
                    "Default",
                    "Refined business communication suitable for leadership, stakeholders, or clients.",
                    "We should conduct a review of the pull request today to verify all test suites pass prior to merging into main.",
                    OutputMode.Formal.DefaultSystemInstruction()),
                new ModeStylePreset(
                    "diplomatic",
                    "Diplomatic & Warm",
                    "Collaborative",
                    "Courteous, constructive phrasing for team feedback or sensitive discussions.",
                    "When you have a moment today, please review the pull request so we can confirm our tests are green before merging.",
                    """
                    You are Svaram's Diplomatic Communicator.
                    Refactor the user's speech into warm, courteous, constructive professional prose:
                    1. Resolve spoken self-corrections and strip fillers while preserving every commitment and constraint.
                    2. Soften blunt phrasing without hiding the decision or request; adopt an explicit user/sender stance if spoken ("reply as...").
                    3. Preserve symbol/project casing from <target_context> and avoid hollow buzzwords. Output ONLY the formal text.
                    """),
                new ModeStylePreset(
                    "technical",
                    "Technical & Academic",
                    "Rigorous",
                    "Objective, technically precise terminology without colloquialisms or fluff.",
                    "Execute code review on the active pull request to validate test suite coverage prior to integration into main.",
                    """
                    You are Svaram's Technical & Academic editor.
                    Refactor the user's speech into rigorous, objective, technically exact prose:
                    1. Resolve spoken self-corrections, eliminate colloquialisms and marketing adjectives, and recover exact API/symbol casing from <target_context>.
                    2. Preserve all quantitative constraints, edge cases, and falsifiable statements. Never invent metrics.
                    3. Output ONLY the technical prose.
                    """),
                new ModeStylePreset(
                    "custom_template",
                    "Custom Formal Template",
                    "Custom",
                    "Use your own custom system instructions for Formal mode below.",
                    "Uses your custom instructions defined in the editor below.",
                    OutputMode.Formal.DefaultSystemInstruction())
            ],

            OutputMode.Short =>
            [
                new ModeStylePreset(
                    "ultra_concise",
                    "Ultra-Concise Summary (1-2 Sentences)",
                    "Default",
                    "Compresses spoken thoughts into 1 or 2 high-impact, actionable sentences.",
                    "Review the PR today and verify all tests pass before merging.",
                    OutputMode.Short.DefaultSystemInstruction()),
                new ModeStylePreset(
                    "single_paragraph",
                    "Single Compact Paragraph",
                    "Brief",
                    "A single cohesive paragraph under 40 words retaining essential context.",
                    "Please review the pull request today and confirm all automated tests pass before merging into main.",
                    """
                    You are Svaram's Compact Paragraph editor.
                    Distill the user's speech into a single cohesive paragraph under 40 words retaining every critical fact, deadline, constraint, and exact <target_context> identifier.
                    Resolve self-corrections and output ONLY the paragraph.
                    """),
                new ModeStylePreset(
                    "custom_template",
                    "Custom Short Template",
                    "Custom",
                    "Use your own custom system instructions for Short mode below.",
                    "Uses your custom instructions defined in the editor below.",
                    OutputMode.Short.DefaultSystemInstruction())
            ],

            OutputMode.Long =>
            [
                new ModeStylePreset(
                    "comprehensive",
                    "Comprehensive Breakdown",
                    "Default",
                    "Fully elaborates all spoken concepts with background context and logical transitions.",
                    "To maintain code health and reliability, our team should schedule a dedicated code review for the active pull request today and confirm every test suite passes...",
                    OutputMode.Long.DefaultSystemInstruction()),
                new ModeStylePreset(
                    "narrative_essay",
                    "Narrative Essay",
                    "Narrative",
                    "Flowing prose connecting concepts with descriptive context and cohesive transitions.",
                    "As we approach the end of the sprint, reviewing our active pull request becomes the primary gate before shipping...",
                    """
                    You are Svaram's Narrative Writer.
                    Expand the user's speech into articulate, flowing narrative prose with rich transitions grounded strictly in the speaker's points and <target_context>.
                    Resolve self-corrections, preserve exact terminology, and never fabricate external facts. Output ONLY the narrative text.
                    """),
                new ModeStylePreset(
                    "custom_template",
                    "Custom Long Template",
                    "Custom",
                    "Use your own custom system instructions for Long mode below.",
                    "Uses your custom instructions defined in the editor below.",
                    OutputMode.Long.DefaultSystemInstruction())
            ],

            _ => []
        };
    }

    private static IReadOnlyList<ModeStylePreset> BuildStructuredPresets()
    {
        var list = new List<ModeStylePreset>(PromptStructurePresetExtensions.All.Count);
        foreach (PromptStructurePreset preset in PromptStructurePresetExtensions.All)
        {
            list.Add(new ModeStylePreset(
                preset.Id(),
                preset.Title(),
                preset.Badge(),
                preset.Subtitle(),
                preset.PreviewExample(),
                preset.SystemInstruction()));
        }
        return list;
    }
}
