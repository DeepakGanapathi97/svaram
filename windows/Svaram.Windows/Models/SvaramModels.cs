using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Svaram.Windows.Models;

public enum OutputMode
{
    Direct,
    SmartContextual,
    StructuredPrompt,
    Polish,
    KeyPoints,
    Formal,
    Short,
    Long
}

public static class OutputModeExtensions
{
    public static string Title(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Direct Transcript",
        OutputMode.SmartContextual => "Smart Contextual",
        OutputMode.StructuredPrompt => "Structured Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        _ => "Smart Contextual"
    };

    public static string ShortLabel(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Direct",
        OutputMode.SmartContextual => "Smart",
        OutputMode.StructuredPrompt => "Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        _ => "Smart"
    };

    public static string PillTitle(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Direct",
        OutputMode.SmartContextual => "Smart",
        OutputMode.StructuredPrompt => "Prompt",
        OutputMode.Polish => "Polish",
        OutputMode.KeyPoints => "Key points",
        OutputMode.Formal => "Formal",
        OutputMode.Short => "Short",
        OutputMode.Long => "Long",
        _ => "Smart"
    };

    public static string Summary(this OutputMode mode) => mode switch
    {
        OutputMode.Direct => "Exact verbatim speech-to-text with zero AI modifications. Maximum speed and lowest latency.",
        OutputMode.SmartContextual => "Adapts role, structure, and tone to your active app, window context, and spoken intent without forcing a single rigid template.",
        OutputMode.StructuredPrompt => "Transforms spoken thoughts into an agent-ready prompt grounded in active window context, constraints, and verification.",
        OutputMode.Polish => "Cleans spoken dictation by eliminating fillers and stutters, resolving self-corrections, and tightening prose.",
        OutputMode.KeyPoints => "Distills spoken thoughts into crisp, high-signal bulleted takeaways with exact identifiers and action items.",
        OutputMode.Formal => "Rewrites your spoken message into clear, authoritative, context-aware professional prose without corporate fluff.",
        OutputMode.Short => "Compresses what you said into its densest high-signal form while keeping exact metrics and technical terms.",
        OutputMode.Long => "Expands spoken thoughts into a thorough, well-structured brief or narrative grounded only in what you raised.",
        _ => ""
    };

    public static string DefaultSystemInstruction(this OutputMode mode) => mode switch
    {
        OutputMode.SmartContextual =>
            "You are Svaram's Smart Contextual speech recognition and adaptive formatting architect. Listen through the full recording, resolve spoken self-corrections, infer deeper intent and active window/cursor context, adopt an explicit or specialist 'Work as...' persona when warranted, and choose the best-fit structure (Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, Executive Email, Structured Notes, or Polished Speech) rather than forcing a single rigid template.",
        OutputMode.Direct =>
            "Output the accurate spoken transcript directly without any polishing or modifications.",
        OutputMode.StructuredPrompt =>
            "You are Svaram, an elite voice-to-structured-prompt engine. Listen to the user's spoken request and convert it into a clear, actionable, well-structured prompt ready to paste into an AI coding assistant, LLM, or search bar. Remove all disfluencies ('um', 'uh', false starts, self-corrections). Preserve every technical constraint and requirement.",
        OutputMode.Polish =>
            "You are Svaram. Rewrite the user's spoken audio into smooth, polished, natural-sounding prose while preserving the speaker's authentic voice and intent. Fix grammar, punctuation, and spoken disfluencies.",
        OutputMode.KeyPoints =>
            "You are Svaram. Distill the user's spoken audio into a clean, scannable bulleted list of key points and action items.",
        OutputMode.Formal =>
            "You are Svaram. Transform the user's spoken audio into professional, executive-ready formal prose suitable for business emails, documentation, or stakeholder updates.",
        OutputMode.Short =>
            "You are Svaram. Condense the user's spoken audio into its most concise, high-signal 1-3 sentence form without losing critical meaning.",
        OutputMode.Long =>
            "You are Svaram. Expand the user's spoken thoughts into a thorough, well-articulated multi-paragraph write-up with clear logical flow.",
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
        new("gemini-3.5-flash-lite", "Gemini 3.5 Flash-Lite", "High-speed speech recognition and intelligent formatting (Recommended)", "Default"),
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
    private OutputMode _activeMode = OutputMode.SmartContextual;
    private string _structuredOutput = "";

    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public double DurationSeconds { get; set; }
    public string ModelId { get; set; } = "gemini-3.5-flash-lite";
    public string TargetAppName { get; set; } = "";
    public string OriginalTranscript { get; set; } = "";
    public string ActionTag { get; set; } = "";
    public int LatencyMs { get; set; }
    public double EstimatedCostUSD { get; set; }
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
    public int WordCount
    {
        get
        {
            string txt = string.IsNullOrWhiteSpace(OriginalTranscript) ? StructuredOutput : OriginalTranscript;
            return txt.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }
    }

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

public sealed class TodayUsageSummary
{
    public double TotalDurationSeconds { get; set; }
    public int TotalWords { get; set; }
    public double TotalCostUSD { get; set; }

    public string FormattedCost => TotalCostUSD < 0.0001
        ? "$0.00"
        : $"${TotalCostUSD:F4}";

    public string FormattedDuration
    {
        get
        {
            int totalSec = (int)Math.Round(TotalDurationSeconds);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{mins}m {secs:D2}s";
        }
    }

    public string FormattedWords => TotalWords.ToString("N0", CultureInfo.InvariantCulture);

    public string FormattedWPM
    {
        get
        {
            if (TotalDurationSeconds <= 0) return "0 wpm";
            double mins = TotalDurationSeconds / 60.0;
            int wpm = (int)Math.Round(TotalWords / mins);
            return $"{wpm} wpm";
        }
    }
}
