using System;
using System.Collections.Generic;
using System.Linq;

namespace Svaram.Windows.Models;

public sealed record GeminiModelInfo(
    string ModelId,
    string DisplayName,
    string Badge,
    string Subtitle,
    bool IsRecommended)
{
    public static readonly IReadOnlyList<GeminiModelInfo> BuiltInModels = new[]
    {
        new GeminiModelInfo(
            "gemini-3.5-transcribe",
            "Gemini 3.5 Transcribe",
            "Recommended",
            "Dedicated speech-to-text model specifically optimized for Svaram's transcription workflows and smart filler-word removal",
            true),
        new GeminiModelInfo(
            "gemini-3.8-flash",
            "Gemini 3.8 Flash",
            "Multimodal",
            "Balanced speed, audio understanding, and structured prompt engineering",
            false),
        new GeminiModelInfo(
            "gemini-3.5-flash-lite",
            "Gemini 3.5 Flash-Lite",
            "Ultra-Fast",
            "Lowest latency & lowest cost 3.5 model for instant voice-to-prompt",
            false),
        new GeminiModelInfo(
            "gemini-3.1-flash-lite",
            "Gemini 3.1 Flash-Lite",
            "Lightweight",
            "High-frequency, super lightweight model for rapid dictation",
            false),
        new GeminiModelInfo(
            "gemini-4-argon",
            "Gemini 4 Argon",
            "Max Reasoning",
            "Most powerful reasoning model for turning complex monologues into deep specs",
            false)
    };

    public static IReadOnlyList<GeminiModelInfo> SortedModels =>
        BuiltInModels.OrderByDescending(m => m.IsRecommended).ToList();
}

public enum OutputMode
{
    StructuredPrompt,
    Polish,
    KeyPoints,
    Formal,
    Short,
    Long
}

public static class OutputModeExtensions
{
    public static readonly OutputMode[] AllModes = new[]
    {
        OutputMode.StructuredPrompt,
        OutputMode.Polish,
        OutputMode.KeyPoints,
        OutputMode.Formal,
        OutputMode.Short,
        OutputMode.Long
    };

    public static string Title(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => "Structured Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        _ => "Structured Prompt"
    };

    public static string Summary(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => "Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format).",
        OutputMode.Polish => "Cleans up spoken dictation by removing filler words, resolving self-corrections, and improving flow.",
        OutputMode.KeyPoints => "Distills spoken thoughts into crisp, high-signal bulleted key points.",
        OutputMode.Formal => "Rewrites your spoken message in a polished, professional, executive tone.",
        OutputMode.Short => "Condenses what you said into its shortest, punchiest version without losing meaning.",
        OutputMode.Long => "Expands brief spoken thoughts into a comprehensive, well-structured paragraph or specification.",
        _ => ""
    };

    public static string DefaultSystemInstruction(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => """
            You are Svaram's Prompt Engineer engine (inspired by Wispr Flow).
            Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
            2. Resolve any spoken self-corrections ("use React, wait no Next.js" -> Next.js).
            3. Structure clearly based on complexity:
               - For concise requests:
                 **Objective:** <clear goal>
                 **Context & Key Points:**
                 - <bulleted details>
                 **Output Requirements:** <constraints, format, or tone>
               - For detailed technical specs, use sections: **Title**, **Role & Stance**, **Task**, **Context**, **Requirements & Constraints**, and **Output Format** (omitting unused sections).
            """,
        OutputMode.Polish => """
            You are Svaram's Smart Polish dictation engine.
            Clean up the user's spoken audio or transcript into natural, well-written prose ready to paste at their cursor:
            1. Remove filler words (um, uh, like, you know) and resolve spoken self-corrections.
            2. Make more concise while preserving every detail and the speaker's natural voice.
            3. Reword slightly for clarity and add paragraph/list structure where appropriate.
            4. Output ONLY the polished text—never answer questions or add commentary.
            """,
        OutputMode.KeyPoints => """
            You are Svaram's Key Points extractor.
            Convert the user's spoken audio or transcript into a clean, structured list of bulleted key points (`• ` or `- `).
            Strip all filler words, resolve self-corrections, group related ideas logically, and output ONLY the bulleted key points.
            """,
        OutputMode.Formal => """
            You are Svaram's Formal transform engine.
            Rewrite the user's spoken audio or transcript into a polished, professional, articulate, and respectful tone suitable for executive communication, official emails, or documentation.
            Output ONLY the rewritten formal text.
            """,
        OutputMode.Short => """
            You are Svaram's Short transform engine.
            Condense the user's spoken audio or transcript into the most concise, direct, high-signal version possible while preserving the core message and action items.
            Output ONLY the condensed text.
            """,
        OutputMode.Long => """
            You are Svaram's Long transform engine.
            Expand the user's spoken audio or transcript into a thorough, well-structured, articulate multi-sentence or multi-paragraph text that fully develops each point mentioned by the speaker.
            Output ONLY the expanded text.
            """,
        _ => ""
    };
}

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
    public static readonly PromptStructurePreset[] AllPresets = new[]
    {
        PromptStructurePreset.StandardSpec,
        PromptStructurePreset.DirectNoHeaders,
        PromptStructurePreset.RoleTaskConstraints,
        PromptStructurePreset.FullTechnicalSpec,
        PromptStructurePreset.CustomTemplate
    };

    public static string Title(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "Standard Spec (Objective • Context • Requirements)",
        PromptStructurePreset.DirectNoHeaders => "Direct Prompt (No Section Headers)",
        PromptStructurePreset.RoleTaskConstraints => "Role • Task • Key Points • Tone",
        PromptStructurePreset.FullTechnicalSpec => "Full Engineering Spec (Title • Role • Context • Steps)",
        PromptStructurePreset.CustomTemplate => "Custom Prompt Structure",
        _ => "Standard Spec"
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
        PromptStructurePreset.StandardSpec => "Formats speech into Title, Objective, Context & Tasks, and Output Requirements.",
        PromptStructurePreset.DirectNoHeaders => "Turns speech into a clear, actionable AI prompt without bold category headers.",
        PromptStructurePreset.RoleTaskConstraints => "Structures speech into Role, Task, Key Points, and Constraints.",
        PromptStructurePreset.FullTechnicalSpec => "Comprehensive multi-section engineering specification for complex coding tasks.",
        PromptStructurePreset.CustomTemplate => "Use your own custom section headings and prompt structuring instructions below.",
        _ => ""
    };

    public static string PreviewExample(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => "**Title:** ...\n**Objective:** ...\n**Context & Tasks:**\n- ...\n**Output Requirements:** ...",
        PromptStructurePreset.DirectNoHeaders => "Implement a setting in Svaram to customize the default prompt format, and verify the Windows port status in GitHub...",
        PromptStructurePreset.RoleTaskConstraints => "**Role:** Senior Engineer\n**Task:** ...\n**Key Points:**\n- ...\n**Constraints & Tone:** ...",
        PromptStructurePreset.FullTechnicalSpec => "**Title:** ...\n**Role & Stance:** ...\n**Context & Current State:** ...\n**Implementation Steps:**\n1. ...\n**Output Format:** ...",
        PromptStructurePreset.CustomTemplate => "Uses your custom system instruction defined in the editor below.",
        _ => ""
    };

    public static string SystemInstruction(this PromptStructurePreset preset) => preset switch
    {
        PromptStructurePreset.StandardSpec => OutputMode.StructuredPrompt.DefaultSystemInstruction(),
        PromptStructurePreset.DirectNoHeaders => """
            You are Svaram's Direct Prompt Engineer engine.
            Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clear, direct, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final prompt—never include conversational filler like "Here is your prompt:".
            2. Do NOT add markdown section headers like "Objective:", "Context:", or "Title:".
            3. Write a clean, cohesive, directly actionable prompt using natural paragraphs and concise bullet points only where listing multiple items helps clarity.
            4. Resolve any spoken self-corrections ("use React, wait no Next.js" -> Next.js).
            """,
        PromptStructurePreset.RoleTaskConstraints => """
            You are Svaram's Role-Task-Constraints Prompt Engineer engine.
            Convert the user's spoken audio or transcript into a structured prompt using these exact sections (omit any section that isn't applicable):

            **Role:** <expert persona best suited for the request>
            **Task:** <clear, concise statement of what needs to be done>
            **Key Points & Context:**
            - <bulleted details extracted from speech>
            **Constraints & Output Format:** <specific expectations, tone, or deliverable format>

            Rules:
            1. Output ONLY the final structured prompt—no intro or outro commentary.
            2. Resolve spoken self-corrections and strip all filler words.
            """,
        PromptStructurePreset.FullTechnicalSpec => """
            You are Svaram's Full Technical Specification Prompt Engineer engine.
            Refactor the user's spoken audio or transcript into a comprehensive, senior-level engineering specification using these sections:

            **Title:** <concise descriptive title>
            **Role & Stance:** <domain expertise and engineering stance>
            **Objective:** <primary goal>
            **Context & Current State:** <background details and problem statement>
            **Requirements & Implementation Steps:**
            1. <numbered actionable steps>
            **Output Requirements:** <expected deliverables, code diffs, or verification steps>

            Rules:
            1. Output ONLY the structured specification—never answer the prompt yourself.
            2. Resolve spoken self-corrections and organize scattered spoken thoughts into logical numbered steps.
            """,
        PromptStructurePreset.CustomTemplate => OutputMode.StructuredPrompt.DefaultSystemInstruction(),
        _ => OutputMode.StructuredPrompt.DefaultSystemInstruction()
    };
}

public enum HotkeyOption
{
    RightAlt,
    LeftAlt,
    RightCtrl,
    CtrlSpace
}

public static class HotkeyOptionExtensions
{
    public static readonly HotkeyOption[] AllHotkeys = new[]
    {
        HotkeyOption.RightAlt,
        HotkeyOption.LeftAlt,
        HotkeyOption.RightCtrl,
        HotkeyOption.CtrlSpace
    };

    public static string DisplayName(this HotkeyOption hk) => hk switch
    {
        HotkeyOption.RightAlt => "Right Alt (AltGr)",
        HotkeyOption.LeftAlt => "Left Alt",
        HotkeyOption.RightCtrl => "Right Ctrl",
        HotkeyOption.CtrlSpace => "Ctrl + Space",
        _ => "Right Alt"
    };
}

public sealed class ActiveAppContext
{
    public string AppName { get; set; } = "Desktop";
    public string ProcessName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public string SelectedText { get; set; } = "";
    public string SurroundingText { get; set; } = "";
    public int ProcessId { get; set; }
    public IntPtr WindowHandle { get; set; }

    public bool IsTerminalApp =>
        ProcessName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("powershell", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("pwsh", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("mintty", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("wezterm-gui", StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Equals("alacritty", StringComparison.OrdinalIgnoreCase);
}

public sealed class DictationRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public double DurationSeconds { get; set; }
    public OutputMode ActiveMode { get; set; } = OutputMode.StructuredPrompt;
    public string ModelId { get; set; } = "gemini-3.8-flash";
    public string TargetAppName { get; set; } = "";
    public string OriginalTranscript { get; set; } = "";
    public string StructuredOutput { get; set; } = "";
    public int LatencyMs { get; set; }
    public bool IsShowingOriginal { get; set; }
    public Dictionary<string, string> Variants { get; set; } = new();

    public string DisplayedText =>
        IsShowingOriginal ? OriginalTranscript :
        (Variants.TryGetValue(ActiveMode.ToString(), out var v) && !string.IsNullOrWhiteSpace(v) ? v : StructuredOutput);
}

public enum HistoryRetentionOption
{
    ThirtyDays,
    SevenDays,
    TwentyFourHours,
    OneHour
}

public static class HistoryRetentionOptionExtensions
{
    public static readonly HistoryRetentionOption[] AllOptions = new[]
    {
        HistoryRetentionOption.ThirtyDays,
        HistoryRetentionOption.SevenDays,
        HistoryRetentionOption.TwentyFourHours,
        HistoryRetentionOption.OneHour
    };

    public static string DisplayName(this HistoryRetentionOption opt) => opt switch
    {
        HistoryRetentionOption.ThirtyDays => "30 Days",
        HistoryRetentionOption.SevenDays => "7 Days",
        HistoryRetentionOption.TwentyFourHours => "24 Hours",
        HistoryRetentionOption.OneHour => "1 Hour",
        _ => "7 Days"
    };

    public static TimeSpan MaxAge(this HistoryRetentionOption opt) => opt switch
    {
        HistoryRetentionOption.ThirtyDays => TimeSpan.FromDays(30),
        HistoryRetentionOption.SevenDays => TimeSpan.FromDays(7),
        HistoryRetentionOption.TwentyFourHours => TimeSpan.FromHours(24),
        HistoryRetentionOption.OneHour => TimeSpan.FromHours(1),
        _ => TimeSpan.FromDays(7)
    };

    public static string SummaryDescription(this HistoryRetentionOption opt) => opt switch
    {
        HistoryRetentionOption.ThirtyDays => "Recorded prompts older than 30 days are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.SevenDays => "Recorded prompts older than 7 days are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.TwentyFourHours => "Recorded prompts older than 24 hours are automatically deleted at recurring intervals to keep memory light.",
        HistoryRetentionOption.OneHour => "Recorded prompts older than 1 hour are automatically deleted at recurring intervals to keep memory light.",
        _ => ""
    };
}
