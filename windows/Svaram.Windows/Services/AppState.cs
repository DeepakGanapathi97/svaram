using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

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

    private static readonly string AppDataFolder = InitializeAppDataFolder();
    private static readonly string SettingsPath = Path.Combine(AppDataFolder, "settings.json");
    private static readonly string HistoryPath = Path.Combine(AppDataFolder, "history.json");

    private static string InitializeAppDataFolder()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string newDir = Path.Combine(localApp, "Svaram");
        string legacyDir = Path.Combine(localApp, "Svara");

        Directory.CreateDirectory(newDir);
        if (Directory.Exists(legacyDir))
        {
            string legacySettings = Path.Combine(legacyDir, "settings.json");
            string newSettings = Path.Combine(newDir, "settings.json");
            if (!File.Exists(newSettings) && File.Exists(legacySettings))
            {
                try { File.Copy(legacySettings, newSettings); } catch { }
            }

            string legacyHistory = Path.Combine(legacyDir, "history.json");
            string newHistory = Path.Combine(newDir, "history.json");
            if (!File.Exists(newHistory) && File.Exists(legacyHistory))
            {
                try { File.Copy(legacyHistory, newHistory); } catch { }
            }
        }
        return newDir;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<bool>? OnFloatingPillVisibilityChanged;
    public event Action? OnOpenHubRequested;

    public WasapiAudioCaptureService AudioService { get; } = new();
    public UIAutomationBridge AutomationBridge { get; } = new();
    public Win32KeyboardHookService HotkeyService { get; } = new();

    private string _apiKey = "";
    private bool _isApiKeySaved;
    private string _selectedModelId = "gemini-3.5-transcribe";
    private string _customModelId = "";
    private bool _useCustomModelId;
    private OutputMode _selectedMode = OutputMode.StructuredPrompt;
    private PromptStructurePreset _promptStructurePreset = PromptStructurePreset.StandardSpec;
    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;
    private HistoryRetentionOption _historyRetention = HistoryRetentionOption.SevenDays;
    private bool _autoPasteIntoActiveApp = true;
    private bool _restoreClipboardAfterPaste;
    private bool _showFloatingPill = true;
    private PillStateKind _pillState = PillStateKind.Resting;
    private string _pillStatusLabel = "Svaram";
    private ActiveAppContext _activeContext = new();
    private CancellationTokenSource? _resetCts;
    private Timer? _retentionTimer;
    private Guid? _transformingRecordId;

    public List<DictationRecord> History { get; private set; } = new();
    public List<string> DictionaryTerms { get; private set; } = new()
    {
        "Svaram", "Gemini 3.8 Flash", "Wispr Flow", "Antigravity", "Windows", "WPF"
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

    public string CustomModelId
    {
        get => _customModelId;
        set { _customModelId = value; OnPropertyChanged(); SaveSettings(); }
    }

    public bool UseCustomModelId
    {
        get => _useCustomModelId;
        set { _useCustomModelId = value; OnPropertyChanged(); SaveSettings(); }
    }

    public string EffectiveModelId =>
        UseCustomModelId && !string.IsNullOrWhiteSpace(CustomModelId)
            ? CustomModelId.Trim()
            : SelectedModelId;

    public OutputMode SelectedMode
    {
        get => _selectedMode;
        set { _selectedMode = value; OnPropertyChanged(); SaveSettings(); }
    }

    public PromptStructurePreset PromptStructurePreset
    {
        get => _promptStructurePreset;
        set { _promptStructurePreset = value; OnPropertyChanged(); SaveSettings(); }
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

    public HistoryRetentionOption HistoryRetention
    {
        get => _historyRetention;
        set
        {
            _historyRetention = value;
            OnPropertyChanged();
            SaveSettings();
            PurgeExpiredHistory();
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

    public Guid? TransformingRecordId
    {
        get => _transformingRecordId;
        set { _transformingRecordId = value; OnPropertyChanged(); }
    }

    private AppState()
    {
        Directory.CreateDirectory(AppDataFolder);
        LoadSettings();
        LoadHistory();
        PurgeExpiredHistory();
        _retentionTimer = new Timer(
            _ => Application.Current?.Dispatcher.BeginInvoke(PurgeExpiredHistory),
            null,
            TimeSpan.FromSeconds(60),
            TimeSpan.FromSeconds(60));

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

    public string GetInstruction(OutputMode mode)
    {
        if (mode == OutputMode.StructuredPrompt)
        {
            if (PromptStructurePreset == PromptStructurePreset.CustomTemplate &&
                CustomPrompts.TryGetValue(mode.ToString(), out var custom) &&
                !string.IsNullOrWhiteSpace(custom))
            {
                return custom;
            }
            return PromptStructurePreset.SystemInstruction();
        }

        if (CustomPrompts.TryGetValue(mode.ToString(), out var customOther) &&
            !string.IsNullOrWhiteSpace(customOther))
        {
            return customOther;
        }
        return mode.DefaultSystemInstruction();
    }

    public void SetInstruction(string text, OutputMode mode)
    {
        string trimmed = (text ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed)) return;
        CustomPrompts[mode.ToString()] = trimmed;
        if (mode == OutputMode.StructuredPrompt && trimmed != PromptStructurePreset.SystemInstruction())
        {
            _promptStructurePreset = PromptStructurePreset.CustomTemplate;
            OnPropertyChanged(nameof(PromptStructurePreset));
        }
        SaveSettings();
    }

    public void ResetInstruction(OutputMode mode)
    {
        CustomPrompts.Remove(mode.ToString());
        if (mode == OutputMode.StructuredPrompt && PromptStructurePreset == PromptStructurePreset.CustomTemplate)
        {
            _promptStructurePreset = PromptStructurePreset.StandardSpec;
            OnPropertyChanged(nameof(PromptStructurePreset));
        }
        SaveSettings();
    }

    public void AddDictionaryWord(string word)
    {
        string trimmed = (word ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed) || DictionaryTerms.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            return;
        DictionaryTerms.Add(trimmed);
        SaveSettings();
        OnPropertyChanged(nameof(DictionaryTerms));
    }

    public void RemoveDictionaryWord(string word)
    {
        DictionaryTerms.RemoveAll(w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));
        SaveSettings();
        OnPropertyChanged(nameof(DictionaryTerms));
    }

    public void ToggleShowOriginal(Guid recordId)
    {
        var rec = History.FirstOrDefault(r => r.Id == recordId);
        if (rec == null) return;
        rec.IsShowingOriginal = !rec.IsShowingOriginal;
        SaveHistory();
        OnPropertyChanged(nameof(History));
    }

    public void DeleteHistoryRecord(Guid recordId)
    {
        History.RemoveAll(r => r.Id == recordId);
        SaveHistory();
        OnPropertyChanged(nameof(History));
    }

    public void PurgeExpiredHistory()
    {
        var cutoff = DateTime.Now.AddSeconds(-_historyRetention.MaxAgeSeconds());
        int removed = History.RemoveAll(r => r.Timestamp < cutoff);
        if (removed > 0)
        {
            SaveHistory();
            OnPropertyChanged(nameof(History));
        }
    }

    public void ClearHistory()
    {
        History.Clear();
        SaveHistory();
        OnPropertyChanged(nameof(History));
    }

    public async Task SelectOrGenerateVariantAsync(Guid recordId, OutputMode mode)
    {
        var rec = History.FirstOrDefault(r => r.Id == recordId);
        if (rec == null) return;

        rec.IsShowingOriginal = false;
        rec.ActiveMode = mode;

        if (rec.Variants.TryGetValue(mode.ToString(), out var existing) && !string.IsNullOrWhiteSpace(existing))
        {
            Clipboard.SetText(existing);
            SaveHistory();
            OnPropertyChanged(nameof(History));
            return;
        }

        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            OnOpenHubRequested?.Invoke();
            return;
        }

        TransformingRecordId = recordId;
        try
        {
            string source = string.IsNullOrWhiteSpace(rec.OriginalTranscript) ? rec.StructuredOutput : rec.OriginalTranscript;
            string instruction = GetInstruction(mode);
            string transformed = await GeminiService.Shared.TransformTextAsync(
                source,
                ApiKey,
                EffectiveModelId,
                mode,
                instruction,
                DictionaryTerms);

            if (!string.IsNullOrWhiteSpace(transformed))
            {
                rec.Variants[mode.ToString()] = transformed;
                rec.ActiveMode = mode;
                rec.IsShowingOriginal = false;
                Clipboard.SetText(transformed);
                SaveHistory();
            }
        }
        catch
        {
            // Keep existing card state on network error
        }
        finally
        {
            TransformingRecordId = null;
            OnPropertyChanged(nameof(History));
        }
    }

    public async Task CreateCardFromQuickTextAsync(string rawText)
    {
        string raw = (rawText ?? "").Trim();
        if (string.IsNullOrEmpty(raw) || string.IsNullOrWhiteSpace(ApiKey)) return;

        var mode = SelectedMode;
        string model = EffectiveModelId;
        string instruction = GetInstruction(mode);
        var started = DateTime.UtcNow;

        string output = await GeminiService.Shared.TransformTextAsync(
            raw,
            ApiKey,
            model,
            mode,
            instruction,
            DictionaryTerms);

        if (string.IsNullOrWhiteSpace(output)) return;

        int latencyMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
        var record = new DictationRecord
        {
            DurationSeconds = Math.Max(3, raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 3.0),
            ActiveMode = mode,
            ModelId = model,
            TargetAppName = "Svaram Studio",
            OriginalTranscript = raw,
            StructuredOutput = output,
            LatencyMs = latencyMs
        };
        record.Variants[mode.ToString()] = output;

        PurgeExpiredHistory();
        History.Insert(0, record);
        SaveHistory();
        Clipboard.SetText(output);
        OnPropertyChanged(nameof(History));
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
        PillStatusLabel = "Svaram";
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

        PillStatusLabel = "Svaram";
        PillState = PillStateKind.Processing;
        var started = DateTime.UtcNow;

        try
        {
            var mode = SelectedMode;
            string model = EffectiveModelId;
            string instruction = GetInstruction(mode);

            var result = await GeminiService.Shared.ProcessAudioAsync(
                capture.WavData,
                ApiKey,
                model,
                mode,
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
                ActiveMode = mode,
                ModelId = model,
                TargetAppName = _activeContext.AppName,
                OriginalTranscript = string.IsNullOrWhiteSpace(result.OriginalTranscript) ? result.StructuredOutput : result.OriginalTranscript,
                StructuredOutput = result.StructuredOutput,
                LatencyMs = latencyMs
            };
            record.Variants[mode.ToString()] = result.StructuredOutput;

            PurgeExpiredHistory();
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

            PillStatusLabel = "Svaram";
            PillState = PillStateKind.Completed;
            SchedulePillReset(0.65);
        }
        catch
        {
            PillStatusLabel = "Svaram";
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
            if (root.TryGetProperty("selectedModelId", out var m)) _selectedModelId = m.GetString() ?? "gemini-3.5-transcribe";
            if (root.TryGetProperty("customModelId", out var cm)) _customModelId = cm.GetString() ?? "";
            if (root.TryGetProperty("useCustomModelId", out var ucm)) _useCustomModelId = ucm.GetBoolean();
            if (root.TryGetProperty("selectedMode", out var sm) && Enum.TryParse<OutputMode>(sm.GetString(), out var parsedMode))
                _selectedMode = parsedMode;
            if (root.TryGetProperty("promptStructurePreset", out var psp) && Enum.TryParse<PromptStructurePreset>(psp.GetString(), out var parsedPreset))
                _promptStructurePreset = parsedPreset;
            if (root.TryGetProperty("selectedHotkey", out var shk) && Enum.TryParse<HotkeyOption>(shk.GetString(), out var parsedHk))
                _selectedHotkey = parsedHk;
            if (root.TryGetProperty("historyRetention", out var hr) && Enum.TryParse<HistoryRetentionOption>(hr.GetString(), out var parsedRetention))
                _historyRetention = parsedRetention;
            if (root.TryGetProperty("autoPaste", out var ap)) _autoPasteIntoActiveApp = ap.GetBoolean();
            if (root.TryGetProperty("restoreClipboard", out var rc)) _restoreClipboardAfterPaste = rc.GetBoolean();
            if (root.TryGetProperty("showFloatingPill", out var sfp)) _showFloatingPill = sfp.GetBoolean();
            if (root.TryGetProperty("dictionaryTerms", out var dt) && dt.ValueKind == JsonValueKind.Array)
            {
                var terms = dt.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                if (terms.Count > 0) DictionaryTerms = terms;
            }
            if (root.TryGetProperty("customPrompts", out var cp) && cp.ValueKind == JsonValueKind.Object)
            {
                var map = new Dictionary<string, string>();
                foreach (var prop in cp.EnumerateObject())
                {
                    map[prop.Name] = prop.Value.GetString() ?? "";
                }
                CustomPrompts = map;
            }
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
                customModelId = _customModelId,
                useCustomModelId = _useCustomModelId,
                selectedMode = _selectedMode.ToString(),
                promptStructurePreset = _promptStructurePreset.ToString(),
                selectedHotkey = _selectedHotkey.ToString(),
                historyRetention = _historyRetention.ToString(),
                autoPaste = _autoPasteIntoActiveApp,
                restoreClipboard = _restoreClipboardAfterPaste,
                showFloatingPill = _showFloatingPill,
                dictionaryTerms = DictionaryTerms,
                customPrompts = CustomPrompts
            };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void LoadHistory()
    {
        try
        {
            if (File.Exists(HistoryPath))
            {
                var loaded = JsonSerializer.Deserialize<List<DictationRecord>>(File.ReadAllText(HistoryPath));
                if (loaded != null && loaded.Count > 0)
                {
                    History = loaded;
                    return;
                }
            }
        }
        catch { }

        // Seed starter example matching macOS if empty
        var sample = new DictationRecord
        {
            Timestamp = DateTime.Now.AddMinutes(-2),
            DurationSeconds = 42,
            ActiveMode = OutputMode.StructuredPrompt,
            ModelId = "gemini-3.8-flash",
            TargetAppName = "VS Code",
            OriginalTranscript = "implement a setting in svaram to customize the default prompt structure format and check the status of the windows port in github",
            StructuredOutput = "**Title:** Svaram Prompt Structuring Customization & Windows Status\n\n**Objective:**\nAdd a user-facing preference in Settings allowing users to customize or toggle the default prompt structure format.\n\n**Output Requirements:**\n- Provide preset formats (Standard Spec, Direct Prompt, Role-Task-Constraints, Full Spec, Custom) and inline system prompt editor.",
            LatencyMs = 590
        };
        sample.Variants[OutputMode.StructuredPrompt.ToString()] = sample.StructuredOutput;
        sample.Variants[OutputMode.Polish.ToString()] = "Implement a setting in Svaram to customize the default prompt structure format, and verify the status of the Windows port in GitHub.";
        History = new List<DictationRecord> { sample };
        SaveHistory();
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
