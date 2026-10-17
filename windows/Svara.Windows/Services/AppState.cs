using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Svara.Windows.Models;

namespace Svara.Windows.Services;

public enum PillStateKind
{
    Resting,
    ListeningPtt,
    ListeningLocked,
    Processing,
    Completed,
    Error
}

public sealed class AppState : INotifyPropertyChanged
{
    public static readonly AppState Shared = new();

    private static readonly string AppDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Svara");
    private static readonly string SettingsPath = Path.Combine(AppDataFolder, "settings.json");
    private static readonly string HistoryPath = Path.Combine(AppDataFolder, "history.json");

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<bool>? OnFloatingPillVisibilityChanged;
    public event Action? OnOpenHubRequested;

    public WasapiAudioCaptureService AudioService { get; } = new();
    public UIAutomationBridge AutomationBridge { get; } = new();
    public Win32KeyboardHookService HotkeyService { get; } = new();

    private string _apiKey = "";
    private bool _isApiKeySaved;
    private string _selectedModelId = "gemini-3.8-flash";
    private OutputMode _selectedMode = OutputMode.StructuredPrompt;
    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;
    private bool _autoPasteIntoActiveApp = true;
    private bool _restoreClipboardAfterPaste;
    private bool _showFloatingPill = true;
    private PillStateKind _pillState = PillStateKind.Resting;
    private string _pillStatusLabel = "Svara";
    private ActiveAppContext _activeContext = new();
    private CancellationTokenSource? _resetCts;

    public List<DictationRecord> History { get; private set; } = new();
    public List<string> DictionaryTerms { get; private set; } = new()
    {
        "Svara", "Gemini 3.8 Flash", "Wispr Flow", "Antigravity", "Windows", "WPF"
    };
    public Dictionary<string, string> CustomPrompts { get; private set; } = new();

    public string ApiKey
    {
        get => _apiKey;
        set { _apiKey = value; OnPropertyChanged(); SaveSettings(); }
    }

    public bool IsApiKeySaved
    {
        get => _isApiKeySaved;
        set { _isApiKeySaved = value; OnPropertyChanged(); SaveSettings(); }
    }

    public string SelectedModelId
    {
        get => _selectedModelId;
        set { _selectedModelId = value; OnPropertyChanged(); SaveSettings(); }
    }

    public OutputMode SelectedMode
    {
        get => _selectedMode;
        set { _selectedMode = value; OnPropertyChanged(); SaveSettings(); }
    }

    public HotkeyOption SelectedHotkey
    {
        get => _selectedHotkey;
        set
        {
            _selectedHotkey = value;
            HotkeyService.SelectedHotkey = value;
            OnPropertyChanged();
            SaveSettings();
        }
    }

    public bool AutoPasteIntoActiveApp
    {
        get => _autoPasteIntoActiveApp;
        set { _autoPasteIntoActiveApp = value; OnPropertyChanged(); SaveSettings(); }
    }

    public bool RestoreClipboardAfterPaste
    {
        get => _restoreClipboardAfterPaste;
        set { _restoreClipboardAfterPaste = value; OnPropertyChanged(); SaveSettings(); }
    }

    public bool ShowFloatingPill
    {
        get => _showFloatingPill;
        set
        {
            _showFloatingPill = value;
            OnPropertyChanged();
            OnFloatingPillVisibilityChanged?.Invoke(_showFloatingPill && _pillState != PillStateKind.Resting);
            SaveSettings();
        }
    }

    public PillStateKind PillState
    {
        get => _pillState;
        set
        {
            _pillState = value;
            OnPropertyChanged();
            OnFloatingPillVisibilityChanged?.Invoke(_showFloatingPill && _pillState != PillStateKind.Resting);
        }
    }

    public string PillStatusLabel
    {
        get => _pillStatusLabel;
        set { _pillStatusLabel = value; OnPropertyChanged(); }
    }

    private AppState()
    {
        Directory.CreateDirectory(AppDataFolder);
        LoadSettings();
        LoadHistory();

        HotkeyService.SelectedHotkey = _selectedHotkey;
        HotkeyService.IsCurrentlyRecording = () => AudioService.IsRecording;
        HotkeyService.IsCurrentlyLocked = () => PillState == PillStateKind.ListeningLocked;

        HotkeyService.OnStartPushToTalk += () =>
            Application.Current.Dispatcher.Invoke(() => StartVoiceSession(locked: false));
        HotkeyService.OnPromoteToLockedMode += () =>
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (AudioService.IsRecording) PillState = PillStateKind.ListeningLocked;
            });
        HotkeyService.OnStopRecording += () =>
            Application.Current.Dispatcher.Invoke(FinishVoiceSession);
        HotkeyService.OnCancelRecording += () =>
            Application.Current.Dispatcher.Invoke(CancelVoiceSession);
    }

    public void StartVoiceSession(bool locked)
    {
        _resetCts?.Cancel();
        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            OnOpenHubRequested?.Invoke();
            return;
        }

        _activeContext = AutomationBridge.CaptureContext();
        PillStatusLabel = "Svara";
        AudioService.StartRecording();
        PillState = locked ? PillStateKind.ListeningLocked : PillStateKind.ListeningPtt;
    }

    public void CancelVoiceSession()
    {
        _resetCts?.Cancel();
        AudioService.CancelRecording();
        PillState = PillStateKind.Resting;
    }

    public async void FinishVoiceSession()
    {
        var capture = AudioService.StopRecording();
        if (capture == null || capture.DurationSeconds < 0.22)
        {
            PillState = PillStateKind.Resting;
            return;
        }

        PillStatusLabel = "Svara";
        PillState = PillStateKind.Processing;
        var started = DateTime.UtcNow;

        try
        {
            string instruction = CustomPrompts.TryGetValue(SelectedMode.ToString(), out var c) && !string.IsNullOrWhiteSpace(c)
                ? c
                : SelectedMode.DefaultSystemInstruction();

            var result = await GeminiService.Shared.ProcessAudioAsync(
                capture.WavData,
                ApiKey,
                SelectedModelId,
                SelectedMode,
                instruction,
                _activeContext,
                DictionaryTerms);

            if (string.IsNullOrWhiteSpace(result.StructuredOutput))
            {
                PillState = PillStateKind.Resting;
                return;
            }

            int latencyMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
            var record = new DictationRecord
            {
                DurationSeconds = capture.DurationSeconds,
                ActiveMode = SelectedMode,
                ModelId = SelectedModelId,
                TargetAppName = _activeContext.AppName,
                OriginalTranscript = result.OriginalTranscript,
                StructuredOutput = result.StructuredOutput,
                LatencyMs = latencyMs
            };
            record.Variants[SelectedMode.ToString()] = result.StructuredOutput;

            History.Insert(0, record);
            SaveHistory();
            OnPropertyChanged(nameof(History));

            if (AutoPasteIntoActiveApp)
            {
                await AutomationBridge.PasteTextAsync(
                    result.StructuredOutput,
                    _activeContext,
                    RestoreClipboardAfterPaste);
            }
            else
            {
                Clipboard.SetText(result.StructuredOutput);
            }

            PillStatusLabel = "Svara";
            PillState = PillStateKind.Completed;
            SchedulePillReset(0.65);
        }
        catch
        {
            PillStatusLabel = "Svara";
            PillState = PillStateKind.Error;
            SchedulePillReset(2.0);
        }
    }

    private void SchedulePillReset(double seconds)
    {
        _resetCts?.Cancel();
        _resetCts = new CancellationTokenSource();
        var token = _resetCts.Token;
        Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), token);
            if (!token.IsCancellationRequested)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (!AudioService.IsRecording) PillState = PillStateKind.Resting;
                });
            }
        }, token);
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsPath));
            var root = doc.RootElement;
            if (root.TryGetProperty("apiKey", out var k)) _apiKey = k.GetString() ?? "";
            _isApiKeySaved = !string.IsNullOrWhiteSpace(_apiKey);
            if (root.TryGetProperty("selectedModelId", out var m)) _selectedModelId = m.GetString() ?? "gemini-3.8-flash";
            if (root.TryGetProperty("autoPaste", out var ap)) _autoPasteIntoActiveApp = ap.GetBoolean();
            if (root.TryGetProperty("restoreClipboard", out var rc)) _restoreClipboardAfterPaste = rc.GetBoolean();
        }
        catch { }
    }

    public void SaveSettings()
    {
        try
        {
            var data = new
            {
                apiKey = _apiKey,
                selectedModelId = _selectedModelId,
                autoPaste = _autoPasteIntoActiveApp,
                restoreClipboard = _restoreClipboardAfterPaste
            };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return;
            History = JsonSerializer.Deserialize<List<DictationRecord>>(File.ReadAllText(HistoryPath)) ?? new();
        }
        catch { }
    }

    public void SaveHistory()
    {
        try
        {
            File.WriteAllText(HistoryPath, JsonSerializer.Serialize(History, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
