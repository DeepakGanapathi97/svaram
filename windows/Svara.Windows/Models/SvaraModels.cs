using System;
using System.Collections.Generic;

namespace Svara.Windows.Models;

public enum OutputMode
{
    StructuredPrompt,
    Polish,
    KeyPoints,
    Formal,
    Short,
    Long,
    CleanDictation,
    CodeArchitect
}

public static class OutputModeExtensions
{
    public static string Title(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => "Structured Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        OutputMode.CleanDictation => "Clean Dictation",
        OutputMode.CodeArchitect => "Code & Technical Spec",
        _ => "Structured Prompt"
    };

    public static string PillTitle(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => "Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        OutputMode.CleanDictation => "Clean",
        OutputMode.CodeArchitect => "Code Spec",
        _ => "Prompt"
    };

    public static string DefaultSystemInstruction(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt =>
            "You are Svara, an elite voice-to-structured-prompt engine. Listen to the user's spoken request and convert it into a clear, actionable, well-structured prompt ready to paste into an AI coding assistant, LLM, or search bar. Remove all disfluencies ('um', 'uh', false starts, self-corrections). Preserve every technical constraint and requirement.",
        OutputMode.Polish =>
            "You are Svara. Rewrite the user's spoken audio into smooth, polished, natural-sounding prose while preserving the speaker's authentic voice and intent. Fix grammar, punctuation, and spoken disfluencies.",
        OutputMode.KeyPoints =>
            "You are Svara. Distill the user's spoken audio into a clean, scannable bulleted list of key points and action items.",
        OutputMode.Formal =>
            "You are Svara. Transform the user's spoken audio into professional, executive-ready formal prose suitable for business emails, documentation, or stakeholder updates.",
        OutputMode.Short =>
            "You are Svara. Condense the user's spoken audio into its most concise, high-signal 1-3 sentence form without losing critical meaning.",
        OutputMode.Long =>
            "You are Svara. Expand the user's spoken thoughts into a thorough, well-articulated multi-paragraph write-up with clear logical flow.",
        OutputMode.CleanDictation =>
            "You are Svara. Transcribe the user's spoken audio into clean, properly punctuated text, stripping filler words and self-corrections.",
        OutputMode.CodeArchitect =>
            "You are Svara. Convert the user's spoken architecture or engineering thoughts into a structured technical specification with requirements, files/symbols, and implementation steps.",
        _ => ""
    };
}

public enum HotkeyOption
{
    RightAlt,
    LeftAlt,
    RightCtrl,
    CtrlSpace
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
