using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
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
    private static readonly string AppDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Svaram");
    private static readonly string SettingsPath = Path.Combine(AppDataFolder, "settings.json");
    private static readonly string HistoryPath = Path.Combine(AppDataFolder, "history.json");

    public static readonly AppState Shared = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<bool>? OnFloatingPillVisibilityChanged;
    public event Action? OnOpenHubRequested;

    public WasapiAudioCaptureService AudioService { get; } = new();
    public UIAutomationBridge AutomationBridge { get; } = new();
    public Win32KeyboardHookService HotkeyService { get; } = new();

    private string _apiKey = "";
    private bool _isApiKeySaved;
    private string _selectedModelId = "gemini-3.5-flash-lite";
    private bool _useCustomModelId;
    private string _customModelId = "";
    private List<string> _fetchedRemoteModels = new();

    private OutputMode _selectedMode = OutputMode.SmartContextual;
    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;
    private HubTab _selectedTab = HubTab.History;
    private string _historySearchQuery = "";

    private bool _autoPasteIntoActiveApp = true;
    private bool _restoreClipboardAfterPaste = true;
    private bool _showFloatingPill = true;
    private PillStateKind _pillState = PillStateKind.Resting;
    private string _pillStatusLabel = "Svaram";
    private ActiveAppContext _activeContext = new();
    private CancellationTokenSource? _resetCts;

    private Guid? _transformingRecordId;
    private Guid? _copiedRecordId;
    private string _quickComposeText = "";
    private bool _isQuickTransforming;
    private string _newDictionaryWord = "";

    public ObservableCollection<DictationRecord> History { get; } = new();
    public ObservableCollection<string> DictionaryTerms { get; } = new();
    public Dictionary<string, string> CustomPrompts { get; } = new();

    public string ApiKey
    {
        get => _apiKey;
        set { _apiKey = value; OnPropertyChanged(); }
    }

    public bool IsApiKeySaved
    {
        get => _isApiKeySaved;
        set { _isApiKeySaved = value; OnPropertyChanged(); }
    }

    public string SelectedModelId
    {
        get => _useCustomModelId && !string.IsNullOrWhiteSpace(_customModelId) ? _customModelId : _selectedModelId;
        set
        {
            _selectedModelId = value;
            _useCustomModelId = false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveModelId));
            SaveSettings();
        }
    }

    public bool UseCustomModelId
    {
        get => _useCustomModelId;
        set
        {
            _useCustomModelId = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveModelId));
            SaveSettings();
        }
    }

    public string CustomModelId
    {
        get => _customModelId;
        set
        {
            _customModelId = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveModelId));
            SaveSettings();
        }
    }

    public string EffectiveModelId => _useCustomModelId && !string.IsNullOrWhiteSpace(_customModelId)
        ? _customModelId
        : _selectedModelId;

    public List<string> FetchedRemoteModels
    {
        get => _fetchedRemoteModels;
        private set { _fetchedRemoteModels = value; OnPropertyChanged(); }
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

    public HubTab SelectedTab
    {
        get => _selectedTab;
        set { _selectedTab = value; OnPropertyChanged(); }
    }

    public string HistorySearchQuery
    {
        get => _historySearchQuery;
        set
        {
            _historySearchQuery = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FilteredHistory));
        }
    }

    public IEnumerable<DictationRecord> FilteredHistory
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_historySearchQuery)) return History;
            string query = _historySearchQuery.Trim();
            return History.Where(r =>
                r.DisplayedText.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                r.OriginalTranscript.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                r.TargetAppName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }
    }

    public TodayUsageSummary TodayUsage
    {
        get
        {
            var today = DateTime.Today;
            var todayRecords = History.Where(r => r.Timestamp.Date == today).ToList();
            double duration = todayRecords.Sum(r => r.DurationSeconds);
            int words = todayRecords.Sum(r => r.WordCount);
            double cost = todayRecords.Sum(r => r.EstimatedCostUSD);
            return new TodayUsageSummary
            {
                TotalDurationSeconds = duration,
                TotalWords = words,
                TotalCostUSD = cost
            };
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

    public Guid? CopiedRecordId
    {
        get => _copiedRecordId;
        set { _copiedRecordId = value; OnPropertyChanged(); }
    }

    public string QuickComposeText
    {
        get => _quickComposeText;
        set { _quickComposeText = value; OnPropertyChanged(); }
    }

    public bool IsQuickTransforming
    {
        get => _isQuickTransforming;
        set { _isQuickTransforming = value; OnPropertyChanged(); }
    }

    public string NewDictionaryWord
    {
        get => _newDictionaryWord;
        set { _newDictionaryWord = value; OnPropertyChanged(); }
    }

    private AppState()
    {
        Directory.CreateDirectory(AppDataFolder);
        LoadSettings();
        LoadHistory();

        if (DictionaryTerms.Count == 0)
        {
            foreach (var term in new[] { "Svaram", "Gemini 3.5 Flash-Lite", "Antigravity", "Windows", "WPF" })
            {
                DictionaryTerms.Add(term);
            }
        }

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
            string instruction = CustomPrompts.TryGetValue(SelectedMode.ToString(), out var c) && !string.IsNullOrWhiteSpace(c)
                ? c
                : SelectedMode.DefaultSystemInstruction();

            var result = await GeminiService.Shared.ProcessAudioAsync(
                capture.WavData,
                ApiKey,
                EffectiveModelId,
                SelectedMode,
                instruction,
                _activeContext,
                DictionaryTerms.ToList());

            if (string.IsNullOrWhiteSpace(result.StructuredOutput))
            {
                PillState = PillStateKind.Resting;
                return;
            }

            int latencyMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
            int words = result.StructuredOutput.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            double cost = (capture.DurationSeconds * 0.00002) + (words * 1.33 / 1_000_000.0) * 0.30;

            var record = new DictationRecord
            {
                DurationSeconds = capture.DurationSeconds,
                ActiveMode = SelectedMode,
                ModelId = EffectiveModelId,
                TargetAppName = _activeContext.AppName,
                OriginalTranscript = result.OriginalTranscript,
                StructuredOutput = result.StructuredOutput,
                ActionTag = result.ActionTag,
                LatencyMs = latencyMs,
                EstimatedCostUSD = cost
            };
            record.Variants[SelectedMode.ToString()] = result.StructuredOutput;

            History.Insert(0, record);
            SaveHistory();
            OnPropertyChanged(nameof(History));
            OnPropertyChanged(nameof(FilteredHistory));
            OnPropertyChanged(nameof(TodayUsage));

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

    public async Task CreateCardFromQuickTextAsync()
    {
        string raw = _quickComposeText.Trim();
        if (string.IsNullOrWhiteSpace(raw) || string.IsNullOrWhiteSpace(ApiKey)) return;

        IsQuickTransforming = true;
        try
        {
            string instruction = CustomPrompts.TryGetValue(SelectedMode.ToString(), out var c) && !string.IsNullOrWhiteSpace(c)
                ? c
                : SelectedMode.DefaultSystemInstruction();

            string structured = await GeminiService.Shared.TransformTextAsync(
                raw,
                ApiKey,
                EffectiveModelId,
                SelectedMode,
                instruction,
                DictionaryTerms.ToList());

            int words = structured.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            double cost = (words * 1.33 / 1_000_000.0) * 0.30;

            var record = new DictationRecord
            {
                DurationSeconds = 0,
                ActiveMode = SelectedMode,
                ModelId = EffectiveModelId,
                TargetAppName = "Quick Compose",
                OriginalTranscript = raw,
                StructuredOutput = structured,
                ActionTag = SelectedMode.ShortLabel(),
                LatencyMs = 0,
                EstimatedCostUSD = cost
            };
            record.Variants[SelectedMode.ToString()] = structured;

            History.Insert(0, record);
            SaveHistory();
            _quickComposeText = "";
            OnPropertyChanged(nameof(QuickComposeText));
            OnPropertyChanged(nameof(History));
            OnPropertyChanged(nameof(FilteredHistory));
            OnPropertyChanged(nameof(TodayUsage));
        }
        catch { }
        finally
        {
            IsQuickTransforming = false;
        }
    }

    public async Task SelectOrGenerateVariantAsync(Guid recordId, OutputMode targetMode)
    {
        var record = History.FirstOrDefault(r => r.Id == recordId);
        if (record == null) return;

        record.ActiveMode = targetMode;

        if (record.Variants.TryGetValue(targetMode.ToString(), out var existing) && !string.IsNullOrWhiteSpace(existing))
        {
            return;
        }

        TransformingRecordId = recordId;
        try
        {
            string source = string.IsNullOrWhiteSpace(record.OriginalTranscript)
                ? record.StructuredOutput
                : record.OriginalTranscript;

            string instruction = CustomPrompts.TryGetValue(targetMode.ToString(), out var c) && !string.IsNullOrWhiteSpace(c)
                ? c
                : targetMode.DefaultSystemInstruction();

            string transformed = await GeminiService.Shared.TransformTextAsync(
                source,
                ApiKey,
                EffectiveModelId,
                targetMode,
                instruction,
                DictionaryTerms.ToList());

            record.Variants[targetMode.ToString()] = transformed;
            SaveHistory();
            OnPropertyChanged(nameof(TodayUsage));
        }
        catch { }
        finally
        {
            TransformingRecordId = null;
        }
    }

    public void ToggleShowOriginal(Guid recordId)
    {
        var record = History.FirstOrDefault(r => r.Id == recordId);
        if (record != null)
        {
            record.IsShowingOriginal = !record.IsShowingOriginal;
        }
    }

    public async void CopyRecord(DictationRecord record)
    {
        Clipboard.SetText(record.DisplayedText);
        CopiedRecordId = record.Id;
        await Task.Delay(1500);
        if (CopiedRecordId == record.Id) CopiedRecordId = null;
    }

    public void DeleteHistoryRecord(Guid recordId)
    {
        var record = History.FirstOrDefault(r => r.Id == recordId);
        if (record != null)
        {
            History.Remove(record);
            SaveHistory();
            OnPropertyChanged(nameof(History));
            OnPropertyChanged(nameof(FilteredHistory));
            OnPropertyChanged(nameof(TodayUsage));
        }
    }

    public void AddDictionaryWord(string word)
    {
        string trimmed = word.Trim();
        if (!string.IsNullOrWhiteSpace(trimmed) && !DictionaryTerms.Contains(trimmed))
        {
            DictionaryTerms.Add(trimmed);
            SaveSettings();
            NewDictionaryWord = "";
        }
    }

    public void RemoveDictionaryWord(string word)
    {
        if (DictionaryTerms.Remove(word))
        {
            SaveSettings();
        }
    }

    public async Task<int> VerifyAndSaveApiKeyAsync()
    {
        string key = _apiKey.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Please enter a Gemini API Key.");

        var models = await GeminiService.Shared.VerifyApiKeyAsync(key);
        FetchedRemoteModels = models;
        _isApiKeySaved = true;
        OnPropertyChanged(nameof(IsApiKeySaved));
        SaveSettings();
        return models.Count;
    }

    public void ReplaceApiKey()
    {
        _isApiKeySaved = false;
        OnPropertyChanged(nameof(IsApiKeySaved));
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
            string json = File.ReadAllText(SettingsPath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("apiKeyEncrypted", out var encProp))
            {
                string enc = encProp.GetString() ?? "";
                if (!string.IsNullOrEmpty(enc))
                {
                    byte[] protectedBytes = Convert.FromBase64String(enc);
                    byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                    _apiKey = Encoding.UTF8.GetString(plainBytes);
                }
            }
            else if (root.TryGetProperty("apiKey", out var k))
            {
                _apiKey = k.GetString() ?? "";
            }

            _isApiKeySaved = !string.IsNullOrWhiteSpace(_apiKey);

            if (root.TryGetProperty("selectedModelId", out var m)) _selectedModelId = m.GetString() ?? "gemini-3.5-flash-lite";
            if (root.TryGetProperty("useCustomModelId", out var ucm)) _useCustomModelId = ucm.GetBoolean();
            if (root.TryGetProperty("customModelId", out var cm)) _customModelId = cm.GetString() ?? "";
            if (root.TryGetProperty("selectedHotkey", out var sh) && Enum.TryParse<HotkeyOption>(sh.GetString(), out var ho)) _selectedHotkey = ho;
            if (root.TryGetProperty("selectedMode", out var sm) && Enum.TryParse<OutputMode>(sm.GetString(), out var om)) _selectedMode = om;
            if (root.TryGetProperty("autoPaste", out var ap)) _autoPasteIntoActiveApp = ap.GetBoolean();
            if (root.TryGetProperty("restoreClipboard", out var rc)) _restoreClipboardAfterPaste = rc.GetBoolean();
            if (root.TryGetProperty("showFloatingPill", out var sfp)) _showFloatingPill = sfp.GetBoolean();

            if (root.TryGetProperty("dictionaryTerms", out var dictArr))
            {
                DictionaryTerms.Clear();
                foreach (var item in dictArr.EnumerateArray())
                {
                    string? s = item.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) DictionaryTerms.Add(s);
                }
            }
        }
        catch { }
    }

    public void SaveSettings()
    {
        try
        {
            string encryptedKey = "";
            if (!string.IsNullOrEmpty(_apiKey))
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(_apiKey);
                byte[] protectedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
                encryptedKey = Convert.ToBase64String(protectedBytes);
            }

            var data = new
            {
                apiKeyEncrypted = encryptedKey,
                selectedModelId = _selectedModelId,
                useCustomModelId = _useCustomModelId,
                customModelId = _customModelId,
                selectedHotkey = _selectedHotkey.ToString(),
                selectedMode = _selectedMode.ToString(),
                autoPaste = _autoPasteIntoActiveApp,
                restoreClipboard = _restoreClipboardAfterPaste,
                showFloatingPill = _showFloatingPill,
                dictionaryTerms = DictionaryTerms.ToList()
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
            var list = JsonSerializer.Deserialize<List<DictationRecord>>(File.ReadAllText(HistoryPath));
            History.Clear();
            if (list != null)
            {
                foreach (var item in list) History.Add(item);
            }
        }
        catch { }
    }

    public void SaveHistory()
    {
        try
        {
            File.WriteAllText(HistoryPath, JsonSerializer.Serialize(History.ToList(), new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
