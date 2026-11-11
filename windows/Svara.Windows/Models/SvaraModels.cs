using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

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

    public static string Summary(this OutputMode mode) => mode switch
    {
        OutputMode.StructuredPrompt => "Structures spoken thoughts into an actionable, constraint-preserving prompt for AI coding assistants.",
        OutputMode.Polish => "Rewrites spoken words into smooth, natural, and grammatically crisp prose while keeping your intent.",
        OutputMode.KeyPoints => "Distills speech into clean, scannable bullet points and action items.",
        OutputMode.Formal => "Elevates spoken thoughts into professional, executive-ready prose for emails or documentation.",
        OutputMode.Short => "Condenses spoken words into the most concise 1-2 sentence core message.",
        OutputMode.Long => "Expands spoken ideas into a well-articulated, multi-paragraph written document.",
        OutputMode.CleanDictation => "Transcribes speech with punctuation, removing filler words and self-corrections.",
        OutputMode.CodeArchitect => "Converts spoken technical reasoning into structured engineering specifications.",
        _ => ""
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

public enum HubTab
{
    History,
    Record,
    Dictionaries,
    Settings,
    HowItWorks
}

public static class HubTabExtensions
{
    public static string Title(this HubTab tab) => tab switch
    {
        HubTab.History => "History",
        HubTab.Record => "Record",
        HubTab.Dictionaries => "Dictionaries",
        HubTab.Settings => "Settings",
        HubTab.HowItWorks => "How It Works",
        _ => "History"
    };

    public static string IconSymbol(this HubTab tab) => tab switch
    {
        HubTab.History => "⏱",
        HubTab.Record => "🎙",
        HubTab.Dictionaries => "📖",
        HubTab.Settings => "⚙",
        HubTab.HowItWorks => "ℹ",
        _ => "•"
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
    public static string DisplayName(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "Right Alt",
        HotkeyOption.LeftAlt => "Left Alt",
        HotkeyOption.RightCtrl => "Right Ctrl",
        HotkeyOption.CtrlSpace => "Ctrl + Space",
        _ => "Right Alt"
    };
}

public sealed record GeminiModelInfo(string ModelId, string DisplayName, string Subtitle, string Badge)
{
    public static readonly IReadOnlyList<GeminiModelInfo> BuiltInModels = new List<GeminiModelInfo>
    {
        new("gemini-3.8-flash", "Gemini 3.8 Flash", "Fast Multimodal Voice (Recommended) • Ultra-low latency voice-to-structured text", "Default"),
        new("gemini-2.5-flash", "Gemini 2.5 Flash", "Balanced Multimodal • Great speed and reasoning", "Fast"),
        new("gemini-2.5-pro", "Gemini 2.5 Pro", "Deep Reasoning • Maximum prompt structuring quality", "Complex")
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

    public static readonly ActiveAppContext Empty = new();
}

public sealed class DictationRecord : INotifyPropertyChanged
{
    private bool _isShowingOriginal;
    private OutputMode _activeMode = OutputMode.StructuredPrompt;
    private string _structuredOutput = "";

    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public double DurationSeconds { get; set; }
    public string ModelId { get; set; } = "gemini-3.8-flash";
    public string TargetAppName { get; set; } = "";
    public string OriginalTranscript { get; set; } = "";
    public int LatencyMs { get; set; }
    public Dictionary<string, string> Variants { get; set; } = new();

    public OutputMode ActiveMode
    {
        get => _activeMode;
        set
        {
            if (_activeMode != value)
            {
                _activeMode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayedText));
                OnPropertyChanged(nameof(ActiveModeTitle));
            }
        }
    }

    public string StructuredOutput
    {
        get => _structuredOutput;
        set
        {
            if (_structuredOutput != value)
            {
                _structuredOutput = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayedText));
            }
        }
    }

    public bool IsShowingOriginal
    {
        get => _isShowingOriginal;
        set
        {
            if (_isShowingOriginal != value)
            {
                _isShowingOriginal = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayedText));
            }
        }
    }

    [JsonIgnore]
    public string ActiveModeTitle => ActiveMode.Title();

    [JsonIgnore]
    public string FormattedTimeAndDuration
    {
        get
        {
            string time = Timestamp.ToString("t");
            int dur = (int)Math.Round(DurationSeconds);
            return $"{time} • {dur}s";
        }
    }

    [JsonIgnore]
    public string DaySectionHeader
    {
        get
        {
            var date = Timestamp.Date;
            var today = DateTime.Today;
            if (date == today) return "Today";
            if (date == today.AddDays(-1)) return "Yesterday";
            return date.ToString("MMMM d, yyyy");
        }
    }

    [JsonIgnore]
    public string DisplayedText
    {
        get
        {
            if (IsShowingOriginal)
            {
                return string.IsNullOrWhiteSpace(OriginalTranscript) ? StructuredOutput : OriginalTranscript;
            }
            if (Variants.TryGetValue(ActiveMode.ToString(), out var variant) && !string.IsNullOrWhiteSpace(variant))
            {
                return variant;
            }
            return StructuredOutput;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
