using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

/// <summary>
/// Central observable application state for Svaram Desktop and automated tests.
/// Fully dependency-injected for isolated offline verification.
/// </summary>
public sealed class AppState : INotifyPropertyChanged, IDisposable
{
    public static readonly IReadOnlyList<string> DefaultDictionaryTerms =
    [
        "Svaram",
        "Gemini 3.5 Flash-Lite",
        "Smart Contextual",
        "Quick Dictation",
        "Windows"
    ];

    private static readonly string[] BlacklistedTokens = BuildBlacklistedTokens();

    private readonly ISettingsStore _settingsStore;
    private readonly ISecureKeyStore _keyStore;
    private readonly IHistoryStore _historyStore;
    private readonly IUsageStore _usageStore;
    private readonly IGeminiClient _geminiClient;
    private readonly Func<CancellationToken, Task<(double? Rate, string SourceName)>> _fxFetcher;
    private readonly Action<bool>? _launchAtLoginSetter;
    private readonly Func<bool>? _launchAtLoginGetter;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly bool _enableSystemMonitors;

    private readonly Dictionary<Guid, CancellationTokenSource> _activeTransformTokens = new();
    private readonly HashSet<Guid> _transformingRecordIds = new();

    private CancellationTokenSource? _statusResetCts;
    private CancellationTokenSource? _activeProcessingCts;
    private CancellationTokenSource? _retentionSweepCts;
    private CancellationTokenSource? _pendingContextCts;
    private Task<ActiveAppContext>? _pendingContextTask;
    private Guid? _activeEnhanceTargetId;

    public IAudioCaptureService AudioService { get; }
    public ITextAutomationBridge AutomationBridge { get; }
    public IGlobalHotkeyService HotkeyService { get; }

    public ObservableCollection<string> DictionaryTerms { get; } = new();
    public ObservableCollection<DictationRecord> History { get; } = new();
    public List<UsageEvent> UsageHistory { get; private set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<bool>? FloatingPillVisibilityChanged;
    public event Action? OpenHubRequested;
    public event Action? ShortcutSettingsRequested;
    public event Action? UsageSettingsRequested;
    public event Action<string>? DiagnosticLogged;

    private string _apiKey = "";
    public string ApiKey
    {
        get => _apiKey;
        set => SetField(ref _apiKey, value ?? "");
    }

    private bool _isApiKeySaved;
    public bool IsApiKeySaved
    {
        get => _isApiKeySaved;
        private set => SetField(ref _isApiKeySaved, value);
    }

    private ApiKeyVerificationState _apiKeyVerificationState = ApiKeyVerificationState.Idle;
    public ApiKeyVerificationState ApiKeyVerificationState
    {
        get => _apiKeyVerificationState;
        private set => SetField(ref _apiKeyVerificationState, value);
    }

    public string EffectiveModelId => GeminiService.TranscriptionModelId;

    private HubTab _selectedTab = HubTab.Studio;
    public HubTab SelectedTab
    {
        get => _selectedTab;
        set => SetField(ref _selectedTab, value);
    }

    private OutputMode _selectedMode = OutputMode.SmartContextual;
    public OutputMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (SetField(ref _selectedMode, value))
            {
                EditingMode = value;
                DraftInstructionText = InstructionFor(value);
                PersistSettings();
                OnPropertyChanged(nameof(ActiveSelectedPresetLabel));
            }
        }
    }

    private PromptStructurePreset _promptStructurePreset = PromptStructurePreset.StandardSpec;
    public PromptStructurePreset PromptStructurePreset
    {
        get => _promptStructurePreset;
        set
        {
            if (SetField(ref _promptStructurePreset, value))
            {
                if (value != PromptStructurePreset.CustomTemplate)
                {
                    DraftInstructionText = InstructionFor(EditingMode);
                }
                PersistSettings();
            }
        }
    }

    private HotkeyOption _selectedHotkey = HotkeyOption.RightAlt;
    public HotkeyOption SelectedHotkey
    {
        get => _selectedHotkey;
        set
        {
            if (SetField(ref _selectedHotkey, value))
            {
                HotkeyService.SelectedHotkey = value;
                PersistSettings();
            }
        }
    }

    private bool _autoPasteIntoActiveApp = true;
    public bool AutoPasteIntoActiveApp
    {
        get => _autoPasteIntoActiveApp;
        set { if (SetField(ref _autoPasteIntoActiveApp, value)) PersistSettings(); }
    }

    private bool _restoreClipboardAfterPaste = true;
    public bool RestoreClipboardAfterPaste
    {
        get => _restoreClipboardAfterPaste;
        set { if (SetField(ref _restoreClipboardAfterPaste, value)) PersistSettings(); }
    }

    private bool _showFloatingPill = true;
    public bool ShowFloatingPill
    {
        get => _showFloatingPill;
        set
        {
            if (SetField(ref _showFloatingPill, value))
            {
                PersistSettings();
                FloatingPillVisibilityChanged?.Invoke(value && !_pillState.IsResting);
            }
        }
    }

    private bool _showDailyStatistics = true;
    public bool ShowDailyStatistics
    {
        get => _showDailyStatistics;
        set { if (SetField(ref _showDailyStatistics, value)) PersistSettings(); }
    }

    private bool _includeCursorContext = true;
    public bool IncludeCursorContext
    {
        get => _includeCursorContext;
        set { if (SetField(ref _includeCursorContext, value)) PersistSettings(); }
    }

    private bool _enableDynamicPersona = true;
    public bool EnableDynamicPersona
    {
        get => _enableDynamicPersona;
        set { if (SetField(ref _enableDynamicPersona, value)) PersistSettings(); }
    }

    private bool _launchAtLogin;
    public bool LaunchAtLogin
    {
        get => _launchAtLogin;
        set
        {
            if (SetField(ref _launchAtLogin, value))
            {
                _launchAtLoginSetter?.Invoke(value);
                PersistSettings();
            }
        }
    }

    private HistoryRetentionOption _historyRetention = HistoryRetentionOption.SevenDays;
    public HistoryRetentionOption HistoryRetention
    {
        get => _historyRetention;
        set
        {
            if (SetField(ref _historyRetention, value))
            {
                PersistSettings();
                PurgeExpiredHistory();
            }
        }
    }

    private UsageCurrency _selectedCurrency = UsageCurrencyExtensions.DefaultCurrency();
    public UsageCurrency SelectedCurrency
    {
        get => _selectedCurrency;
        set
        {
            if (SetField(ref _selectedCurrency, value))
            {
                PersistSettings();
                NotifyUsageMetricsChanged();
            }
        }
    }

    private double _usdToInrRate = 86.50;
    public double UsdToInrRate
    {
        get => _usdToInrRate;
        set
        {
            if (Math.Abs(_usdToInrRate - value) > 0.0001)
            {
                _usdToInrRate = value;
                OnPropertyChanged();
                PersistSettings();
                NotifyUsageMetricsChanged();
            }
        }
    }

    private bool _isFetchingExchangeRate;
    public bool IsFetchingExchangeRate
    {
        get => _isFetchingExchangeRate;
        private set => SetField(ref _isFetchingExchangeRate, value);
    }

    private string _exchangeRateFetchStatus = "";
    public string ExchangeRateFetchStatus
    {
        get => _exchangeRateFetchStatus;
        private set => SetField(ref _exchangeRateFetchStatus, value);
    }

    private long _lastExchangeRateFetchUnixSeconds;

    private Dictionary<string, string> _customPrompts = new();
    private Dictionary<string, string> _selectedModePresets = new();
    private bool _hasSeededStarterHistory;

    private OutputMode _editingMode = OutputMode.StructuredPrompt;
    public OutputMode EditingMode
    {
        get => _editingMode;
        set
        {
            if (SetField(ref _editingMode, value))
            {
                DraftInstructionText = InstructionFor(value);
                OnPropertyChanged(nameof(EditingModePresets));
                OnPropertyChanged(nameof(EditingModeActivePreset));
                OnPropertyChanged(nameof(IsEditingModeModified));
            }
        }
    }

    private string _draftInstructionText = "";
    public string DraftInstructionText
    {
        get => _draftInstructionText;
        set
        {
            if (SetField(ref _draftInstructionText, value ?? ""))
            {
                OnPropertyChanged(nameof(DraftCharCount));
                OnPropertyChanged(nameof(DraftWordCount));
            }
        }
    }

    public int DraftCharCount => DraftInstructionText.Length;
    public int DraftWordCount => GeminiPricingEstimator.CountWords(DraftInstructionText);
    public IReadOnlyList<ModeStylePreset> EditingModePresets => ModeStylePreset.PresetsFor(EditingMode);
    public ModeStylePreset? EditingModeActivePreset => ActivePreset(EditingMode);
    public bool IsEditingModeModified => SelectedPresetId(EditingMode) == "custom_template";
    public string ActiveSelectedPresetLabel => ActivePreset(SelectedMode)?.Title ?? SelectedMode.Title();

    private string _historySearchQuery = "";
    public string HistorySearchQuery
    {
        get => _historySearchQuery;
        set
        {
            if (SetField(ref _historySearchQuery, value ?? ""))
            {
                OnPropertyChanged(nameof(FilteredHistory));
            }
        }
    }

    public IReadOnlyList<DictationRecord> FilteredHistory
    {
        get
        {
            string q = HistorySearchQuery.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(q)) return History;
            return History.Where(r =>
                r.DisplayedText.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.OriginalTranscript.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.TargetAppName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public DictationRecord? LatestRecord => History.Count > 0 ? History[0] : null;

    private Guid? _selectedHistoryRecordId;
    public Guid? SelectedHistoryRecordId
    {
        get => _selectedHistoryRecordId;
        set
        {
            if (SetField(ref _selectedHistoryRecordId, value))
            {
                OnPropertyChanged(nameof(ActiveTranscriptRecord));
            }
        }
    }

    public DictationRecord? ActiveTranscriptRecord
    {
        get
        {
            IReadOnlyList<DictationRecord> list = FilteredHistory;
            if (SelectedHistoryRecordId.HasValue)
            {
                DictationRecord? matched = list.FirstOrDefault(r => r.Id == SelectedHistoryRecordId.Value);
                if (matched != null) return matched;
            }
            return list.FirstOrDefault();
        }
    }

    private string _quickComposeText = "";
    public string QuickComposeText
    {
        get => _quickComposeText;
        set => SetField(ref _quickComposeText, value ?? "");
    }

    private bool _isQuickTransforming;
    public bool IsQuickTransforming
    {
        get => _isQuickTransforming;
        private set => SetField(ref _isQuickTransforming, value);
    }

    private string _newDictionaryWord = "";
    public string NewDictionaryWord
    {
        get => _newDictionaryWord;
        set => SetField(ref _newDictionaryWord, value ?? "");
    }

    private volatile PillIndicatorState _pillState = PillIndicatorState.Resting;
    public PillIndicatorState PillState
    {
        get => _pillState;
        set
        {
            if (!Equals(_pillState, value))
            {
                _pillState = value;
                OnPropertyChanged();
                FloatingPillVisibilityChanged?.Invoke(ShowFloatingPill && !_pillState.IsResting);
            }
        }
    }

    private ActiveAppContext _activeContext = ActiveAppContext.Empty;
    public ActiveAppContext ActiveContext
    {
        get => _activeContext;
        private set => SetField(ref _activeContext, value);
    }

    private Guid? _enhancingRecordId;
    public Guid? EnhancingRecordId
    {
        get => _enhancingRecordId;
        private set => SetField(ref _enhancingRecordId, value);
    }

    private Guid? _pendingDeleteRecordId;
    public Guid? PendingDeleteRecordId
    {
        get => _pendingDeleteRecordId;
        set => SetField(ref _pendingDeleteRecordId, value);
    }

    private Guid? _copiedRecordId;
    public Guid? CopiedRecordId
    {
        get => _copiedRecordId;
        private set => SetField(ref _copiedRecordId, value);
    }

    private string _lastDiagnosticMessage = "";
    public string LastDiagnosticMessage
    {
        get => _lastDiagnosticMessage;
        private set => SetField(ref _lastDiagnosticMessage, value);
    }

    public UsageSummary TodayUsage
    {
        get
        {
            DateTimeOffset localNow = _timeProvider.GetLocalNow();
            DateTimeOffset startOfToday = new(localNow.Year, localNow.Month, localNow.Day, 0, 0, 0, localNow.Offset);
            return Summarize(UsageHistory.Where(e => e.Timestamp >= startOfToday));
        }
    }

    public UsageSummary TotalUsage => Summarize(UsageHistory);

    public AppState(
        ISettingsStore settingsStore,
        ISecureKeyStore keyStore,
        IHistoryStore historyStore,
        IUsageStore usageStore,
        IAudioCaptureService audioService,
        IGlobalHotkeyService hotkeyService,
        ITextAutomationBridge automationBridge,
        IGeminiClient geminiClient,
        Func<CancellationToken, Task<(double? Rate, string SourceName)>>? fxFetcher = null,
        Action<bool>? launchAtLoginSetter = null,
        TimeProvider? timeProvider = null,
        SynchronizationContext? uiContext = null,
        bool enableSystemMonitors = true,
        Func<bool>? launchAtLoginGetter = null)
    {
        _settingsStore = settingsStore;
        _keyStore = keyStore;
        _historyStore = historyStore;
        _usageStore = usageStore;
        AudioService = audioService;
        HotkeyService = hotkeyService;
        AutomationBridge = automationBridge;
        _geminiClient = geminiClient;
        _fxFetcher = fxFetcher ?? (ct => new ExchangeRateService().FetchUsdToInrAsync(ct));
        _launchAtLoginSetter = launchAtLoginSetter;
        _launchAtLoginGetter = launchAtLoginGetter;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _uiContext = uiContext ?? SynchronizationContext.Current;
        _enableSystemMonitors = enableSystemMonitors;

        LoadStateFromStores();
        BindServices();

        if (_enableSystemMonitors)
        {
            AutomationBridge.StartMonitoring();
            AudioService.RefreshPermissionAndDeviceStatus();
            StartRetentionSweepTimer();
            _ = RefreshExchangeRateAsync(force: false);
        }
    }

    public DiagnosticSnapshot GetDiagnostics() => new(
        AudioService.MicPermissionGranted,
        AudioService.HasCaptureDevice,
        AudioService.DefaultDeviceName,
        HotkeyService.IsHookActive,
        AutomationBridge.IsTargetElevatedWindow(),
        AutomationBridge.LastPasteDiagnostic);

    public bool IsTransformingRecord(Guid id) => _transformingRecordIds.Contains(id);

    public string SelectedPresetId(OutputMode mode)
    {
        string key = mode.StorageKey();
        if (_selectedModePresets.TryGetValue(key, out string? found) && !string.IsNullOrWhiteSpace(found))
        {
            return found;
        }
        if (mode == OutputMode.StructuredPrompt)
        {
            return _promptStructurePreset.Id();
        }
        return ModeStylePreset.PresetsFor(mode).FirstOrDefault()?.Id ?? "default";
    }

    public ModeStylePreset? ActivePreset(OutputMode mode)
    {
        string presetId = SelectedPresetId(mode);
        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        return presets.FirstOrDefault(p => p.Id == presetId) ?? presets.FirstOrDefault();
    }

    public void SetPreset(string presetId, OutputMode mode)
    {
        _selectedModePresets[mode.StorageKey()] = presetId;
        if (mode == OutputMode.StructuredPrompt)
        {
            _promptStructurePreset = PromptStructurePresetExtensions.ParseId(presetId);
            OnPropertyChanged(nameof(PromptStructurePreset));
        }

        _editingMode = mode;
        OnPropertyChanged(nameof(EditingMode));
        DraftInstructionText = InstructionFor(mode);
        OnPropertyChanged(nameof(EditingModeActivePreset));
        OnPropertyChanged(nameof(IsEditingModeModified));
        OnPropertyChanged(nameof(ActiveSelectedPresetLabel));
        PersistSettings();
    }

    public string InstructionFor(OutputMode mode)
    {
        string presetId = SelectedPresetId(mode);
        string key = mode.StorageKey();

        if (presetId == "custom_template" && _customPrompts.TryGetValue(key, out string? custom) && !string.IsNullOrWhiteSpace(custom))
        {
            return custom;
        }

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        ModeStylePreset? matched = presets.FirstOrDefault(p => p.Id == presetId);
        if (matched != null) return matched.SystemInstruction;

        if (_customPrompts.TryGetValue(key, out string? customFallback) && !string.IsNullOrWhiteSpace(customFallback))
        {
            return customFallback;
        }

        return mode.DefaultSystemInstruction();
    }

    public void SetInstruction(string text, OutputMode mode)
    {
        string trimmed = text.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        _customPrompts[mode.StorageKey()] = trimmed;
        string activePresetId = SelectedPresetId(mode);
        bool matchesActive = ModeStylePreset.PresetsFor(mode).FirstOrDefault(p => p.Id == activePresetId)?.SystemInstruction == trimmed;
        if (!matchesActive)
        {
            _selectedModePresets[mode.StorageKey()] = "custom_template";
            if (mode == OutputMode.StructuredPrompt)
            {
                _promptStructurePreset = PromptStructurePreset.CustomTemplate;
                OnPropertyChanged(nameof(PromptStructurePreset));
            }
        }
        DraftInstructionText = trimmed;
        OnPropertyChanged(nameof(EditingModeActivePreset));
        OnPropertyChanged(nameof(IsEditingModeModified));
        OnPropertyChanged(nameof(ActiveSelectedPresetLabel));
        PersistSettings();
    }

    public void ResetInstruction(OutputMode mode)
    {
        _customPrompts.Remove(mode.StorageKey());
        string defaultPresetId = ModeStylePreset.PresetsFor(mode).FirstOrDefault()?.Id ?? "default";
        SetPreset(defaultPresetId, mode);
    }

    public void NavigateToShortcutSettings()
    {
        SelectedTab = HubTab.Preferences;
        ShortcutSettingsRequested?.Invoke();
    }

    public void NavigateToUsageSettings()
    {
        SelectedTab = HubTab.Preferences;
        UsageSettingsRequested?.Invoke();
    }

    public void PreviewFloatingPill(double durationSeconds = 5.0)
    {
        _statusResetCts?.Cancel();
        PillState = PillIndicatorState.ListeningLocked();
        SchedulePillReset(durationSeconds);
    }

    public void ToggleVoiceSessionFromUi()
    {
        if (AudioService.IsRecording)
        {
            _ = FinishVoiceSessionAsync();
        }
        else
        {
            _ = StartVoiceSessionAsync(locked: true);
        }
    }

    public void ToggleEnhancePrompt(Guid recordId)
    {
        if (AudioService.IsRecording)
        {
            if (EnhancingRecordId == recordId)
            {
                _ = FinishVoiceSessionAsync();
            }
            else
            {
                CancelVoiceSession();
                StartEnhancingPrompt(recordId);
            }
        }
        else
        {
            StartEnhancingPrompt(recordId);
        }
    }

    public void StartEnhancingPrompt(Guid recordId)
    {
        if (History.All(r => r.Id != recordId)) return;
        EnhancingRecordId = recordId;
        _ = StartVoiceSessionAsync(locked: true);
    }

    public async Task StartVoiceSessionAsync(bool locked)
    {
        if (AudioService.IsRecording) return;

        _statusResetCts?.Cancel();
        _activeProcessingCts?.Cancel();
        _activeProcessingCts = null;
        ClearEnhanceTransformState(_activeEnhanceTargetId);

        string trimmedKey = ApiKey.Trim();
        if (string.IsNullOrEmpty(trimmedKey))
        {
            EnhancingRecordId = null;
            PillState = PillIndicatorState.Error("Set Gemini API Key in Preferences");
            SelectedTab = HubTab.Preferences;
            OpenHubRequested?.Invoke();
            SchedulePillReset(3.5);
            return;
        }

        if (!AudioService.MicPermissionGranted)
        {
            bool granted = await AudioService.RequestMicrophonePermissionAsync();
            if (!granted)
            {
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Error("Microphone access disabled in Windows Privacy");
                SchedulePillReset(4.0);
                return;
            }
        }

        _pendingContextCts?.Cancel();
        _pendingContextCts?.Dispose();
        _pendingContextCts = null;
        _pendingContextTask = null;

        // Instant zero-stall pill & mic startup (<15ms); run heavy UIA COM tree query asynchronously in background
        ActiveAppContext fastContext = AutomationBridge.CaptureFastContext();
        ActiveContext = IncludeCursorContext ? fastContext : fastContext.WithoutCursorContext();
        PillState = locked ? PillIndicatorState.ListeningLocked() : PillIndicatorState.ListeningPtt();

        _geminiClient.PrewarmConnection(trimmedKey);

        try
        {
            AudioService.StartRecording();
        }
        catch (Exception ex)
        {
            EnhancingRecordId = null;
            PillState = PillIndicatorState.Error(ex.Message);
            SchedulePillReset(4.0);
            return;
        }

        if (IncludeCursorContext)
        {
            var ctxCts = new CancellationTokenSource();
            _pendingContextCts = ctxCts;
            _pendingContextTask = AutomationBridge.EnrichContextAsync(fastContext, ctxCts.Token);
        }
    }

    public void CancelVoiceSession()
    {
        bool wasRecording = AudioService.IsRecording;
        bool wasProcessing = PillState.Kind == PillStateKind.Processing;

        _statusResetCts?.Cancel();
        _activeProcessingCts?.Cancel();
        _activeProcessingCts = null;
        _pendingContextCts?.Cancel();
        _pendingContextCts?.Dispose();
        _pendingContextCts = null;
        _pendingContextTask = null;
        ClearEnhanceTransformState(_activeEnhanceTargetId);

        AudioService.CancelRecording(playAbortSound: wasRecording);
        if (!wasRecording && wasProcessing)
        {
            AudioService.PlayAbortSound();
        }

        ActiveContext = ActiveAppContext.Empty;
        EnhancingRecordId = null;
        PillState = PillIndicatorState.Resting;
    }

    public async Task FinishVoiceSessionAsync()
    {
        AudioCaptureResult? capture = AudioService.StopRecording();
        Task<ActiveAppContext>? pendingCtxTask = _pendingContextTask;
        _pendingContextTask = null;
        _pendingContextCts?.Dispose();
        _pendingContextCts = null;

        if (capture == null)
        {
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            EnhancingRecordId = null;
            PillState = PillIndicatorState.Resting;
            return;
        }

        // Micro-tap guard (< 0.8s)
        if (capture.DurationSeconds < 0.8)
        {
            AudioService.PlayAbortSound();
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            EnhancingRecordId = null;
            PillState = PillIndicatorState.Resting;
            return;
        }

        bool speechPresent = capture.HasDetectedSpeech || AudioWavProcessor.HasAudibleSpeech(capture.WavData);
        if (!speechPresent)
        {
            AudioService.PlayAbortSound();
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            EnhancingRecordId = null;
            PillState = PillIndicatorState.Completed("No speech detected");
            SchedulePillReset(1.6);
            return;
        }

        AudioService.PlayCompletionSound();

        if (pendingCtxTask != null)
        {
            try
            {
                ActiveAppContext enriched = await pendingCtxTask.WaitAsync(TimeSpan.FromMilliseconds(220));
                ActiveContext = IncludeCursorContext ? enriched : enriched.WithoutCursorContext();
            }
            catch { }
        }

        Guid? targetEnhanceId = EnhancingRecordId;
        EnhancingRecordId = null;
        if (targetEnhanceId.HasValue)
        {
            _activeEnhanceTargetId = targetEnhanceId.Value;
            _transformingRecordIds.Add(targetEnhanceId.Value);
            OnPropertyChanged(nameof(IsTransformingRecord));
        }

        OutputMode currentMode = SelectedMode;
        string currentKey = ApiKey;
        bool allowCursor = IncludeCursorContext;
        bool allowPersona = EnableDynamicPersona;
        ActiveAppContext currentContext = allowCursor ? ActiveContext : ActiveContext.WithoutCursorContext();
        string customInstruction = InstructionFor(currentMode);
        List<string> terms = DictionaryTerms.ToList();
        bool shouldSkip = currentMode == OutputMode.Direct;

        string initialStatus = targetEnhanceId.HasValue
            ? "Enhancing prompt"
            : (shouldSkip
                ? "Transcribing speech"
                : (currentMode == OutputMode.SmartContextual
                    ? $"Formatting for {(string.IsNullOrWhiteSpace(currentContext.AppName) ? "Active App" : currentContext.AppName)}"
                    : currentMode.ProcessingStatusText()));

        PillState = PillIndicatorState.Processing(initialStatus);
        DateTimeOffset startClock = _timeProvider.GetUtcNow();

        _activeProcessingCts?.Cancel();
        var cts = new CancellationTokenSource();
        _activeProcessingCts = cts;

        try
        {
            if (targetEnhanceId.HasValue)
            {
                await ExecuteEnhanceFlowAsync(
                    targetEnhanceId.Value,
                    capture,
                    currentKey,
                    allowCursor,
                    allowPersona,
                    currentContext,
                    terms,
                    cts.Token);
                return;
            }

            GeminiAudioProcessResult result = await _geminiClient.ProcessAudioAsync(
                capture.PayloadBytes,
                capture.MimeType,
                currentKey,
                EffectiveModelId,
                currentMode,
                shouldSkip,
                customInstruction,
                currentContext,
                terms,
                allowCursor,
                allowPersona,
                onStatusUpdate: s => PostToUi(() => PillState = PillIndicatorState.Processing(s)),
                ct: cts.Token);

            if (cts.IsCancellationRequested) return;

            int latencyMs = (int)Math.Max(1, (_timeProvider.GetUtcNow() - startClock).TotalMilliseconds);
            string cleanOutput = SmartPromptBuilder.StripJsonArtifactsIfNeeded(result.StructuredOutput).Trim();
            if (string.IsNullOrEmpty(cleanOutput))
            {
                AudioService.PlayAbortSound();
                PillState = PillIndicatorState.Completed("No speech detected");
                ActiveContext = ActiveAppContext.Empty;
                SchedulePillReset(1.6);
                return;
            }

            int audioTokens = GeminiPricingEstimator.EstimateAudioTokens(capture.DurationSeconds);
            int spokenWords = Math.Max(
                GeminiPricingEstimator.CountWords(result.OriginalTranscript),
                GeminiPricingEstimator.CountWords(cleanOutput));

            int promptTokens = result.Usage is { PromptTokenCount: > 0 }
                ? result.Usage.PromptTokenCount
                : audioTokens + (string.IsNullOrWhiteSpace(customInstruction) ? 120 : GeminiPricingEstimator.EstimateTextTokens(customInstruction) + 120);
            int candidateTokens = result.Usage is { CandidatesTokenCount: > 0 }
                ? result.Usage.CandidatesTokenCount
                : Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(cleanOutput));
            int additionalInputTokens = Math.Max(0, promptTokens - audioTokens);

            double estCost = GeminiPricingEstimator.CalculateCost(
                actualPromptTokens: promptTokens,
                actualCandidateTokens: candidateTokens,
                audioDurationSeconds: capture.DurationSeconds,
                inputTokens: additionalInputTokens,
                outputTokens: candidateTokens,
                isPolished: !shouldSkip);

            var record = new DictationRecord
            {
                Timestamp = _timeProvider.GetUtcNow(),
                DurationSeconds = capture.DurationSeconds,
                ActiveMode = currentMode,
                ModelId = EffectiveModelId,
                TargetAppName = currentContext.AppName,
                OriginalTranscript = string.IsNullOrWhiteSpace(result.OriginalTranscript) ? cleanOutput : result.OriginalTranscript,
                LatencyMs = latencyMs,
                PromptTokens = promptTokens,
                CandidateTokens = candidateTokens,
                EstimatedCostUsd = estCost
            };
            record.SetVariant(currentMode, cleanOutput);

            PrependHistory(record);
            RecordUsageEvent(
                capture.DurationSeconds,
                additionalInputTokens,
                candidateTokens,
                spokenWords,
                !shouldSkip,
                GeminiService.TranscriptionModelId,
                shouldSkip ? null : GeminiService.RewritingModelId,
                estCost);

            string statusMsg = string.IsNullOrWhiteSpace(result.DisplayStatus)
                ? currentMode.CompletedStatusText()
                : result.DisplayStatus;

            bool isSelfTarget = string.Equals(currentContext.ProcessName, "Svaram", StringComparison.OrdinalIgnoreCase);
            if (!isSelfTarget && AutoPasteIntoActiveApp)
            {
                PillState = PillIndicatorState.Processing($"Pasting into {(string.IsNullOrWhiteSpace(currentContext.AppName) ? "active app" : currentContext.AppName)}");
                bool pasted = await AutomationBridge.PasteTextAsync(cleanOutput, currentContext, RestoreClipboardAfterPaste);
                PillState = pasted
                    ? PillIndicatorState.Completed(statusMsg)
                    : PillIndicatorState.Completed($"{cleanOutput.Length} chars copied (target blocked auto-paste)");
            }
            else
            {
                AutomationBridge.CopyTextToClipboard(cleanOutput, markPrivate: true);
                PillState = PillIndicatorState.Completed(currentMode.CopiedStatusText());
            }

            SchedulePillReset(2.2);
        }
        catch (OperationCanceledException)
        {
            // Explicit Esc / close cancellation
        }
        catch (Exception ex)
        {
            LogDiagnostic("VoiceSession", ex.Message);
            PillState = PillIndicatorState.Error(ex.Message);
            SchedulePillReset(3.5);
        }
        finally
        {
            if (targetEnhanceId.HasValue)
            {
                ClearEnhanceTransformState(targetEnhanceId.Value);
            }
        }
    }

    private async Task ExecuteEnhanceFlowAsync(
        Guid targetId,
        AudioCaptureResult capture,
        string apiKey,
        bool allowCursor,
        bool allowPersona,
        ActiveAppContext currentContext,
        List<string> terms,
        CancellationToken ct)
    {
        DictationRecord? targetRecord = History.FirstOrDefault(r => r.Id == targetId);
        if (targetRecord == null)
        {
            ActiveContext = ActiveAppContext.Empty;
            PillState = PillIndicatorState.Resting;
            return;
        }

        PillState = PillIndicatorState.Processing("Enhancing prompt");
        GeminiAudioProcessResult sttResult = await _geminiClient.ProcessAudioAsync(
            capture.PayloadBytes,
            capture.MimeType,
            apiKey,
            EffectiveModelId,
            OutputMode.Direct,
            skipPolishing: true,
            customSystemInstruction: "",
            appContext: ActiveAppContext.Empty,
            dictionaryTerms: terms,
            includeCursorContext: false,
            enableDynamicPersona: false,
            ct: ct);

        ct.ThrowIfCancellationRequested();
        string newSpeech = sttResult.OriginalTranscript.Trim();
        if (string.IsNullOrEmpty(newSpeech))
        {
            AudioService.PlayAbortSound();
            PillState = PillIndicatorState.Resting;
            ActiveContext = ActiveAppContext.Empty;
            return;
        }

        string combined = $"{targetRecord.OriginalTranscript}\n\n[Additional Context]: {newSpeech}";
        OutputMode mode = targetRecord.ActiveMode;
        ActiveAppContext recordContext = string.IsNullOrWhiteSpace(targetRecord.TargetAppName)
            ? currentContext
            : new ActiveAppContext(
                targetRecord.TargetAppName,
                "",
                ActiveAppContext.Categorize("", targetRecord.TargetAppName));

        string updatedOutput;
        int rewriteInTokens = 0;
        int rewriteOutTokens = 0;

        if (mode == OutputMode.Direct)
        {
            updatedOutput = combined;
        }
        else if (mode == OutputMode.SmartContextual)
        {
            GeminiSmartTransformResult smart = await _geminiClient.SmartTransformTextAsync(
                combined, apiKey, EffectiveModelId, recordContext, terms, allowCursor, allowPersona, ct);
            updatedOutput = smart.TransformedText;
            rewriteInTokens = smart.Usage?.PromptTokenCount ?? (GeminiPricingEstimator.EstimateTextTokens(combined) + 120);
            rewriteOutTokens = smart.Usage?.CandidatesTokenCount ?? Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(updatedOutput));
        }
        else
        {
            (string txt, GeminiUsageMetadata? u) = await _geminiClient.TransformTextAsync(
                combined, apiKey, EffectiveModelId, mode, InstructionFor(mode), recordContext, terms, allowCursor, allowPersona, ct);
            updatedOutput = txt;
            rewriteInTokens = u?.PromptTokenCount ?? (GeminiPricingEstimator.EstimateTextTokens(combined) + 120);
            rewriteOutTokens = u?.CandidatesTokenCount ?? Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(updatedOutput));
        }

        ct.ThrowIfCancellationRequested();
        string cleanOut = SmartPromptBuilder.StripJsonArtifactsIfNeeded(updatedOutput).Trim();
        int audioTokens = GeminiPricingEstimator.EstimateAudioTokens(capture.DurationSeconds);
        int sttInTokens = sttResult.Usage is { PromptTokenCount: > 0 } ? sttResult.Usage.PromptTokenCount : audioTokens + 120;
        int sttOutTokens = sttResult.Usage is { CandidatesTokenCount: > 0 } ? sttResult.Usage.CandidatesTokenCount : Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(newSpeech));
        int totPrompt = sttInTokens + rewriteInTokens;
        int totCand = sttOutTokens + rewriteOutTokens;
        int addIn = Math.Max(0, totPrompt - audioTokens);
        double cost = GeminiPricingEstimator.CalculateCost(totPrompt, totCand, capture.DurationSeconds, addIn, totCand, mode != OutputMode.Direct);

        targetRecord.OriginalTranscript = combined;
        targetRecord.SetVariant(mode, cleanOut);
        targetRecord.DurationSeconds += capture.DurationSeconds;
        targetRecord.IsShowingOriginal = false;
        targetRecord.PromptTokens = (targetRecord.PromptTokens ?? 0) + totPrompt;
        targetRecord.CandidateTokens = (targetRecord.CandidateTokens ?? 0) + totCand;
        targetRecord.EstimatedCostUsd = (targetRecord.EstimatedCostUsd ?? 0) + cost;

        _historyStore.Save(History);
        CopyRecord(targetRecord);

        RecordUsageEvent(
            capture.DurationSeconds,
            addIn,
            totCand,
            GeminiPricingEstimator.CountWords(newSpeech),
            mode != OutputMode.Direct,
            GeminiService.TranscriptionModelId,
            mode == OutputMode.Direct ? null : GeminiService.RewritingModelId,
            cost);

        ActiveContext = ActiveAppContext.Empty;
        PillState = PillIndicatorState.Completed("Prompt enhanced & copied");
        SchedulePillReset(1.8);
    }

    public async Task CreateCardFromQuickTextAsync()
    {
        string raw = QuickComposeText.Trim();
        if (string.IsNullOrEmpty(raw)) return;

        string trimmedKey = ApiKey.Trim();
        if (string.IsNullOrEmpty(trimmedKey))
        {
            PillState = PillIndicatorState.Error("Set Gemini API Key in Preferences");
            SelectedTab = HubTab.Preferences;
            SchedulePillReset(3.5);
            return;
        }

        IsQuickTransforming = true;
        OutputMode mode = SelectedMode;
        string customInst = InstructionFor(mode);
        List<string> terms = DictionaryTerms.ToList();
        bool allowCursor = IncludeCursorContext;
        bool allowPersona = EnableDynamicPersona;
        ActiveAppContext lastExt = AutomationBridge.LastTargetApp;
        ActiveAppContext baseCtx = (!string.IsNullOrWhiteSpace(lastExt.ProcessName)
            && !string.Equals(lastExt.ProcessName, "Svaram", StringComparison.OrdinalIgnoreCase))
            ? lastExt
            : ActiveAppContext.Empty;
        ActiveAppContext ctx = allowCursor ? baseCtx : baseCtx.WithoutCursorContext();
        DateTimeOffset clock = _timeProvider.GetUtcNow();

        try
        {
            string rawOut;
            GeminiUsageMetadata? usage = null;
            if (mode == OutputMode.Direct)
            {
                rawOut = raw;
            }
            else if (mode == OutputMode.SmartContextual)
            {
                GeminiSmartTransformResult smart = await _geminiClient.SmartTransformTextAsync(
                    raw, trimmedKey, GeminiService.RewritingModelId, ctx, terms, allowCursor, allowPersona);
                rawOut = smart.TransformedText;
                usage = smart.Usage;
            }
            else
            {
                (rawOut, usage) = await _geminiClient.TransformTextAsync(
                    raw, trimmedKey, GeminiService.RewritingModelId, mode, customInst, ctx, terms, allowCursor, allowPersona);
            }

            string cleanedOut = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
                SmartPromptBuilder.SanitizeOutput(rawOut)).Trim();
            string finalOut = string.IsNullOrEmpty(cleanedOut) ? raw : cleanedOut;

            int latencyMs = (int)Math.Max(1, (_timeProvider.GetUtcNow() - clock).TotalMilliseconds);
            bool isPolished = mode != OutputMode.Direct;
            int inToks = isPolished
                ? (usage?.PromptTokenCount is > 0 ? usage.PromptTokenCount : GeminiPricingEstimator.EstimateTextTokens(raw) + 120)
                : 0;
            int outToks = isPolished
                ? (usage?.CandidatesTokenCount is > 0 ? usage.CandidatesTokenCount : GeminiPricingEstimator.EstimateTextTokens(finalOut) + 64)
                : 0;
            double estCost = isPolished
                ? GeminiPricingEstimator.CalculateCost(inToks, outToks, 0, inToks, outToks, true)
                : 0;

            var record = new DictationRecord
            {
                Timestamp = _timeProvider.GetUtcNow(),
                DurationSeconds = Math.Max(3, raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 3.0),
                ActiveMode = mode,
                ModelId = GeminiService.TranscriptionModelId,
                TargetAppName = "Svaram Studio",
                OriginalTranscript = raw,
                LatencyMs = latencyMs,
                PromptTokens = isPolished ? inToks : null,
                CandidateTokens = isPolished ? outToks : null,
                EstimatedCostUsd = isPolished ? estCost : null
            };
            record.SetVariant(mode, finalOut);
            PrependHistory(record);
            QuickComposeText = "";
            CopyText(finalOut, record.Id);

            if (isPolished)
            {
                RecordUsageEvent(
                    0,
                    inToks,
                    outToks,
                    GeminiPricingEstimator.CountWords(finalOut),
                    true,
                    GeminiService.TranscriptionModelId,
                    GeminiService.RewritingModelId,
                    estCost);
            }
        }
        catch (Exception ex)
        {
            LogDiagnostic("QuickTransform", ex.Message);
            PillState = PillIndicatorState.Error(ex.Message);
            SchedulePillReset(3.5);
        }
        finally
        {
            IsQuickTransforming = false;
        }
    }

    public async Task SelectOrGenerateVariantAsync(Guid recordId, OutputMode mode)
    {
        DictationRecord? record = History.FirstOrDefault(r => r.Id == recordId);
        if (record == null) return;

        if (mode == OutputMode.Direct)
        {
            record.IsShowingOriginal = false;
            record.ActiveMode = mode;
            record.SetVariant(mode, record.OriginalTranscript);
            _historyStore.Save(History);
            CopyText(record.OriginalTranscript, record.Id);
            return;
        }

        string? cached = record.TryGetVariant(mode);
        if (!string.IsNullOrEmpty(cached))
        {
            record.IsShowingOriginal = false;
            record.ActiveMode = mode;
            _historyStore.Save(History);
            CopyText(cached, record.Id);
            return;
        }

        string trimmedKey = ApiKey.Trim();
        if (string.IsNullOrEmpty(trimmedKey))
        {
            PillState = PillIndicatorState.Error("Set Gemini API Key in Preferences");
            SelectedTab = HubTab.Preferences;
            SchedulePillReset(3.5);
            return;
        }

        if (_activeTransformTokens.Remove(recordId, out CancellationTokenSource? oldCts))
        {
            oldCts.Cancel();
            oldCts.Dispose();
        }

        var cts = new CancellationTokenSource();
        _activeTransformTokens[recordId] = cts;
        _transformingRecordIds.Add(recordId);
        OnPropertyChanged(nameof(IsTransformingRecord));

        try
        {
            ActiveAppContext recordContext = string.IsNullOrWhiteSpace(record.TargetAppName)
                ? ActiveAppContext.Empty
                : new ActiveAppContext(record.TargetAppName, "", ActiveAppContext.Categorize("", record.TargetAppName));
            List<string> terms = DictionaryTerms.ToList();

            string rawTransformed;
            GeminiUsageMetadata? usage = null;
            if (mode == OutputMode.SmartContextual)
            {
                GeminiSmartTransformResult smart = await _geminiClient.SmartTransformTextAsync(
                    record.OriginalTranscript, trimmedKey, GeminiService.RewritingModelId,
                    recordContext, terms, IncludeCursorContext, EnableDynamicPersona, cts.Token);
                rawTransformed = smart.TransformedText;
                usage = smart.Usage;
            }
            else
            {
                (rawTransformed, usage) = await _geminiClient.TransformTextAsync(
                    record.OriginalTranscript, trimmedKey, GeminiService.RewritingModelId, mode, InstructionFor(mode),
                    recordContext, terms, IncludeCursorContext, EnableDynamicPersona, cts.Token);
            }

            if (cts.IsCancellationRequested) return;

            string clean = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
                SmartPromptBuilder.SanitizeOutput(rawTransformed)).Trim();

            if (!string.IsNullOrEmpty(clean))
            {
                record.SetVariant(mode, clean);
                record.ActiveMode = mode;
                record.IsShowingOriginal = false;
                _historyStore.Save(History);
                CopyText(clean, record.Id);

                int inToks = usage?.PromptTokenCount is > 0 ? usage.PromptTokenCount : GeminiPricingEstimator.EstimateTextTokens(record.OriginalTranscript) + 120;
                int outToks = usage?.CandidatesTokenCount is > 0 ? usage.CandidatesTokenCount : GeminiPricingEstimator.EstimateTextTokens(clean) + 64;
                double cost = GeminiPricingEstimator.CalculateCost(inToks, outToks, 0, inToks, outToks, true);
                RecordUsageEvent(
                    0,
                    inToks,
                    outToks,
                    GeminiPricingEstimator.CountWords(clean),
                    true,
                    GeminiService.TranscriptionModelId,
                    GeminiService.RewritingModelId,
                    cost);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded
        }
        catch (Exception ex)
        {
            LogDiagnostic("SelectVariant", ex.Message);
            PillState = PillIndicatorState.Error(ex.Message);
            SchedulePillReset(3.5);
        }
        finally
        {
            _transformingRecordIds.Remove(recordId);
            if (_activeTransformTokens.TryGetValue(recordId, out CancellationTokenSource? curr) && curr == cts)
            {
                _activeTransformTokens.Remove(recordId);
            }
            cts.Dispose();
            OnPropertyChanged(nameof(IsTransformingRecord));
        }
    }

    public void ToggleShowOriginal(Guid recordId)
    {
        DictationRecord? rec = History.FirstOrDefault(r => r.Id == recordId);
        if (rec == null) return;
        rec.IsShowingOriginal = !rec.IsShowingOriginal;
        _historyStore.Save(History);
    }

    public void CopyRecord(DictationRecord record) => CopyText(record.DisplayedText, record.Id);

    private void CopyText(string text, Guid recordId)
    {
        AutomationBridge.CopyTextToClipboard(text, markPrivate: true);
        CopiedRecordId = recordId;

        _ = Task.Run(async () =>
        {
            await Task.Delay(1500);
            PostToUi(() =>
            {
                if (CopiedRecordId == recordId)
                {
                    CopiedRecordId = null;
                }
            });
        });
    }

    public void DeleteHistoryRecord(Guid recordId)
    {
        if (_activeTransformTokens.Remove(recordId, out CancellationTokenSource? cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
        _transformingRecordIds.Remove(recordId);

        DictationRecord? existing = History.FirstOrDefault(r => r.Id == recordId);
        if (existing != null)
        {
            History.Remove(existing);
        }
        _hasSeededStarterHistory = true;
        PersistSettings();
        _historyStore.Save(History);
        OnPropertyChanged(nameof(FilteredHistory));
        OnPropertyChanged(nameof(LatestRecord));
        OnPropertyChanged(nameof(ActiveTranscriptRecord));
    }

    public void ClearHistory()
    {
        foreach (CancellationTokenSource cts in _activeTransformTokens.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }
        _activeTransformTokens.Clear();
        _transformingRecordIds.Clear();
        History.Clear();
        _hasSeededStarterHistory = true;
        PersistSettings();
        _historyStore.Save(History);
        OnPropertyChanged(nameof(FilteredHistory));
        OnPropertyChanged(nameof(LatestRecord));
        OnPropertyChanged(nameof(ActiveTranscriptRecord));
    }

    public async Task VerifyAndSaveApiKeyAsync()
    {
        string trimmed = ApiKey.Trim();
        ApiKey = trimmed;
        if (string.IsNullOrEmpty(trimmed))
        {
            ApiKeyVerificationState = ApiKeyVerificationState.Invalid("API key cannot be empty");
            return;
        }

        _keyStore.SaveApiKey(trimmed);
        IsApiKeySaved = true;
        ApiKeyVerificationState = ApiKeyVerificationState.Verifying;

        try
        {
            List<string> models = await _geminiClient.VerifyApiKeyAsync(trimmed);
            if (!string.Equals(ApiKey.Trim(), trimmed, StringComparison.Ordinal)) return;
            ApiKeyVerificationState = ApiKeyVerificationState.Valid(models.Count);
            IsApiKeySaved = true;
        }
        catch (Exception ex)
        {
            if (!string.Equals(ApiKey.Trim(), trimmed, StringComparison.Ordinal)) return;
            IsApiKeySaved = false;
            ApiKeyVerificationState = ApiKeyVerificationState.Invalid(ex.Message);
            LogDiagnostic("VerifyKey", ex.Message);
        }
    }

    public void ReplaceApiKey()
    {
        ApiKey = "";
        _keyStore.DeleteApiKey();
        IsApiKeySaved = false;
        ApiKeyVerificationState = ApiKeyVerificationState.Idle;
    }

    public bool AddDictionaryTerm(string raw)
    {
        string trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || IsBlacklistedTerm(trimmed)
            || trimmed.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase)
            || DictionaryTerms.Contains(trimmed, StringComparer.Ordinal))
        {
            return false;
        }

        DictionaryTerms.Add(trimmed);
        PersistSettings();
        return true;
    }

    public void RemoveDictionaryTerm(string term)
    {
        if (DictionaryTerms.Remove(term))
        {
            PersistSettings();
        }
    }

    public void ResetUsage()
    {
        UsageHistory.Clear();
        _usageStore.Save(UsageHistory);
        NotifyUsageMetricsChanged();
    }

    public async Task RefreshExchangeRateAsync(bool force = false)
    {
        if (IsFetchingExchangeRate) return;

        long nowUnix = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
        if (!force && _lastExchangeRateFetchUnixSeconds > 0
            && (nowUnix - _lastExchangeRateFetchUnixSeconds) < 86400
            && UsdToInrRate > 0)
        {
            DateTimeOffset cachedDt = DateTimeOffset.FromUnixTimeSeconds(_lastExchangeRateFetchUnixSeconds).ToLocalTime();
            ExchangeRateFetchStatus = $"Updated at {cachedDt:t}";
            return;
        }

        IsFetchingExchangeRate = true;
        ExchangeRateFetchStatus = "Fetching live FX rates...";
        try
        {
            (double? rate, string source) = await _fxFetcher(CancellationToken.None);
            if (rate.HasValue && rate.Value > 0)
            {
                UsdToInrRate = Math.Round(rate.Value, 2);
                _lastExchangeRateFetchUnixSeconds = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
                PersistSettings();
                ExchangeRateFetchStatus = $"Updated ({source})";
            }
            else
            {
                ExchangeRateFetchStatus = "Using cached rate (offline)";
            }
        }
        catch (Exception ex)
        {
            LogDiagnostic("FXRate", ex.Message);
            ExchangeRateFetchStatus = "Using cached rate (offline)";
        }
        finally
        {
            IsFetchingExchangeRate = false;
        }
    }

    public void PurgeExpiredHistory()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        TimeSpan maxAge = HistoryRetention.MaxAge();
        List<DictationRecord> expired = History.Where(r => (now - r.Timestamp) > maxAge).ToList();
        if (expired.Count == 0) return;

        foreach (DictationRecord rec in expired)
        {
            History.Remove(rec);
        }
        _historyStore.Save(History);
        OnPropertyChanged(nameof(FilteredHistory));
        OnPropertyChanged(nameof(LatestRecord));
        OnPropertyChanged(nameof(ActiveTranscriptRecord));
    }

    public void PrependHistory(DictationRecord record)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        TimeSpan maxAge = HistoryRetention.MaxAge();

        History.Insert(0, record);
        for (int i = History.Count - 1; i >= 0; i--)
        {
            if ((now - History[i].Timestamp) > maxAge || i >= 200)
            {
                History.RemoveAt(i);
            }
        }

        SelectedHistoryRecordId = record.Id;
        _hasSeededStarterHistory = true;
        PersistSettings();
        _historyStore.Save(History);
        OnPropertyChanged(nameof(FilteredHistory));
        OnPropertyChanged(nameof(LatestRecord));
        OnPropertyChanged(nameof(ActiveTranscriptRecord));
    }

    public void RecordUsageEvent(
        double audioDurationSeconds,
        int inputTokens,
        int outputTokens,
        int wordCount,
        bool isPolished,
        string modelStt,
        string? modelRewriter,
        double estimatedCostUsd)
    {
        UsageHistory.Add(new UsageEvent(
            Guid.NewGuid(),
            _timeProvider.GetUtcNow(),
            audioDurationSeconds,
            inputTokens,
            outputTokens,
            wordCount,
            isPolished,
            modelStt,
            modelRewriter,
            estimatedCostUsd));

        if (UsageHistory.Count > 1000)
        {
            UsageHistory = UsageHistory.Skip(UsageHistory.Count - 1000).ToList();
        }
        _usageStore.Save(UsageHistory);
        NotifyUsageMetricsChanged();
    }

    public void FlushStores()
    {
        _historyStore.Flush();
        _usageStore.Flush();
    }

    public static bool IsBlacklistedTerm(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        string lower = text.ToLowerInvariant();
        foreach (string token in BlacklistedTokens)
        {
            if (lower.Contains(token, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static string[] BuildBlacklistedTokens()
    {
        string[] encoded = ["d2lzcHI=", "d2hpc3BlciBmbG93", "d2hpc3BlcmZsb3c=", "Zmxvdy12MQ=="];
        var list = new List<string>(encoded.Length);
        foreach (string item in encoded)
        {
            list.Add(Encoding.UTF8.GetString(Convert.FromBase64String(item)).ToLowerInvariant());
        }
        return list.ToArray();
    }

    private void LoadStateFromStores()
    {
        string? savedKey = _keyStore.LoadApiKey();
        string envKey = _enableSystemMonitors ? (Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "") : "";
        string initialKey = !string.IsNullOrWhiteSpace(savedKey) ? savedKey : envKey;
        _apiKey = initialKey.Trim();
        _isApiKeySaved = !string.IsNullOrEmpty(_apiKey);
        if (string.IsNullOrWhiteSpace(savedKey) && _isApiKeySaved)
        {
            _keyStore.SaveApiKey(_apiKey);
        }

        SettingsSnapshot snap = _settingsStore.Load();
        _selectedMode = snap.SelectedMode;
        _promptStructurePreset = snap.PromptStructurePreset;
        _selectedHotkey = snap.SelectedHotkey;
        _autoPasteIntoActiveApp = snap.AutoPasteIntoActiveApp;
        _restoreClipboardAfterPaste = snap.RestoreClipboardAfterPaste;
        _showFloatingPill = snap.ShowFloatingPill;
        _showDailyStatistics = snap.ShowDailyStatistics;
        _includeCursorContext = snap.IncludeCursorContext;
        _enableDynamicPersona = snap.EnableDynamicPersona;
        _launchAtLogin = _launchAtLoginGetter?.Invoke() ?? snap.LaunchAtLogin;
        _historyRetention = snap.HistoryRetention;
        _selectedCurrency = snap.SelectedCurrency;
        _usdToInrRate = (snap.UsdToInrRate > 0 && Math.Abs(snap.UsdToInrRate - 95.0) > 0.01) ? snap.UsdToInrRate : 86.50;
        _lastExchangeRateFetchUnixSeconds = snap.LastExchangeRateFetchUnixSeconds;
        _hasSeededStarterHistory = snap.HasSeededStarterHistory;
        _customPrompts = new Dictionary<string, string>(snap.CustomPrompts);
        _selectedModePresets = new Dictionary<string, string>(snap.SelectedModePresets);

        var seenTerms = new HashSet<string>(StringComparer.Ordinal);
        foreach (string term in snap.DictionaryTerms.Concat(DefaultDictionaryTerms))
        {
            string clean = term.Trim();
            if (!string.IsNullOrEmpty(clean)
                && !IsBlacklistedTerm(clean)
                && !clean.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase)
                && seenTerms.Add(clean))
            {
                DictionaryTerms.Add(clean);
            }
        }

        List<DictationRecord> loadedHistory = _historyStore.Load();
        if (loadedHistory.Count > 0)
        {
            _hasSeededStarterHistory = true;
            foreach (DictationRecord rec in loadedHistory)
            {
                string displayed = rec.DisplayedText;
                bool isRawJson = displayed.Contains("\"original_transcript\":", StringComparison.Ordinal)
                    || displayed.Contains("\"formatted_text\":", StringComparison.Ordinal);
                if (!isRawJson && !IsBlacklistedTerm(displayed) && !IsBlacklistedTerm(rec.OriginalTranscript))
                {
                    History.Add(rec);
                }
            }
        }
        else if (!_hasSeededStarterHistory)
        {
            _hasSeededStarterHistory = true;
            foreach (DictationRecord rec in CreateStarterHistory(_timeProvider.GetUtcNow()))
            {
                History.Add(rec);
            }
            _historyStore.Save(History);
        }

        List<UsageEvent> loadedUsage = _usageStore.Load();
        if (loadedUsage.Count > 0)
        {
            UsageHistory = loadedUsage;
        }
        else
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            UsageHistory =
            [
                new UsageEvent(Guid.NewGuid(), now.AddMinutes(-2), 82, 160, 110, 205, true,
                    GeminiService.TranscriptionModelId, GeminiService.RewritingModelId,
                    GeminiPricingEstimator.CalculateCost(null, null, 82, 160, 110, true)),
                new UsageEvent(Guid.NewGuid(), now.AddMinutes(-10), 126, 140, 90, 315, true,
                    GeminiService.TranscriptionModelId, GeminiService.RewritingModelId,
                    GeminiPricingEstimator.CalculateCost(null, null, 126, 140, 90, true))
            ];
            _usageStore.Save(UsageHistory);
        }

        _editingMode = _selectedMode;
        _draftInstructionText = InstructionFor(_editingMode);
        PurgeExpiredHistory();
        PersistSettings();
    }

    private void BindServices()
    {
        HotkeyService.SelectedHotkey = SelectedHotkey;
        HotkeyService.IsCurrentlyRecording = () => AudioService.IsRecording;
        HotkeyService.IsSessionActive = () => AudioService.IsRecording || !PillState.IsResting;

        HotkeyService.StartRecordingRequested += () => PostToUi(() => _ = StartVoiceSessionAsync(locked: true));
        HotkeyService.StopRecordingRequested += () => PostToUi(() => _ = FinishVoiceSessionAsync());
        HotkeyService.CancelRecordingRequested += () => PostToUi(CancelVoiceSession);

        AudioService.SilenceTimeoutReached += () => PostToUi(() =>
        {
            if (AudioService.IsRecording)
            {
                CancelVoiceSession();
                PillState = PillIndicatorState.Completed("No speech detected");
                SchedulePillReset(1.6);
            }
        });
    }

    private void ClearEnhanceTransformState(Guid? targetId)
    {
        if (targetId.HasValue)
        {
            _transformingRecordIds.Remove(targetId.Value);
            OnPropertyChanged(nameof(IsTransformingRecord));
        }
        if (_activeEnhanceTargetId == targetId)
        {
            _activeEnhanceTargetId = null;
        }
    }

    private void SchedulePillReset(double seconds)
    {
        _statusResetCts?.Cancel();
        var cts = new CancellationTokenSource();
        _statusResetCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), cts.Token);
                if (!cts.IsCancellationRequested)
                {
                    PostToUi(() =>
                    {
                        if (!AudioService.IsRecording && !cts.IsCancellationRequested)
                        {
                            PillState = PillIndicatorState.Resting;
                            ActiveContext = ActiveAppContext.Empty;
                        }
                    });
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    private void StartRetentionSweepTimer()
    {
        _retentionSweepCts?.Cancel();
        var cts = new CancellationTokenSource();
        _retentionSweepCts = cts;

        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
            try
            {
                while (await timer.WaitForNextTickAsync(cts.Token))
                {
                    PostToUi(PurgeExpiredHistory);
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    private void PersistSettings()
    {
        try
        {
            _settingsStore.Save(new SettingsSnapshot
            {
                SelectedMode = SelectedMode,
                PromptStructurePreset = PromptStructurePreset,
                SelectedHotkey = SelectedHotkey,
                AutoPasteIntoActiveApp = AutoPasteIntoActiveApp,
                RestoreClipboardAfterPaste = RestoreClipboardAfterPaste,
                ShowFloatingPill = ShowFloatingPill,
                ShowDailyStatistics = ShowDailyStatistics,
                IncludeCursorContext = IncludeCursorContext,
                EnableDynamicPersona = EnableDynamicPersona,
                LaunchAtLogin = LaunchAtLogin,
                HistoryRetention = HistoryRetention,
                SelectedCurrency = SelectedCurrency,
                UsdToInrRate = UsdToInrRate,
                LastExchangeRateFetchUnixSeconds = _lastExchangeRateFetchUnixSeconds,
                HasSeededStarterHistory = _hasSeededStarterHistory,
                CustomPrompts = new Dictionary<string, string>(_customPrompts),
                SelectedModePresets = new Dictionary<string, string>(_selectedModePresets),
                DictionaryTerms = DictionaryTerms.ToList()
            });
        }
        catch (Exception ex)
        {
            LogDiagnostic("PersistSettings", ex.Message);
        }
    }

    private UsageSummary Summarize(IEnumerable<UsageEvent> events)
    {
        double totalSecs = 0;
        int totalToks = 0;
        int totalWords = 0;
        double totalCost = 0;
        int polished = 0;
        int direct = 0;
        int count = 0;

        foreach (UsageEvent e in events)
        {
            count++;
            totalSecs += e.AudioDurationSeconds;
            totalToks += GeminiPricingEstimator.EstimateAudioTokens(e.AudioDurationSeconds) + e.InputTokens + e.OutputTokens;
            totalWords += e.WordCount;
            totalCost += e.EstimatedCostUsd;
            if (e.IsPolished) polished++; else direct++;
        }

        return new UsageSummary(totalSecs, totalToks, totalWords, totalCost, count, polished, direct);
    }

    private void NotifyUsageMetricsChanged()
    {
        OnPropertyChanged(nameof(TodayUsage));
        OnPropertyChanged(nameof(TotalUsage));
    }

    private void PostToUi(Action action)
    {
        if (_uiContext != null && SynchronizationContext.Current != _uiContext)
        {
            _uiContext.Post(_ => action(), null);
        }
        else
        {
            action();
        }
    }

    private void LogDiagnostic(string area, string message)
    {
        string line = $"[{area}] {GeminiService.RedactSecrets(message, ApiKey)}";
        LastDiagnosticMessage = line;
        DiagnosticLogged?.Invoke(line);
    }

    private static List<DictationRecord> CreateStarterHistory(DateTimeOffset now)
    {
        var item1 = new DictationRecord
        {
            Timestamp = now.AddMinutes(-3),
            DurationSeconds = 18.5,
            ActiveMode = OutputMode.StructuredPrompt,
            TargetAppName = "Antigravity",
            OriginalTranscript = "in svaram ensure that the hands free shortcut quick dictation feature works across windows 11 and uses the single model gemini 3.5 flash lite pipeline",
            LatencyMs = 720
        };
        item1.SetVariant(OutputMode.StructuredPrompt,
            """
            **Role:** Work as a Senior Windows Systems Engineer specializing in UI Automation and low-latency WASAPI audio pipelines.

            **Objective:** Ensure Svaram's hands-free shortcut and Quick Dictation pipeline operate reliably across Windows 11 on the single-model Gemini 3.5 Flash-Lite architecture.

            **Requirements & Constraints:**
            - Verify single-tap shortcut activation, cursor context capture, and direct Ctrl+V paste behavior without skipping rewrite modes.
            - Maintain low-latency speech formatting (`thinkingLevel: minimal`) and phonetic dictionary accuracy.

            **Verification:** Run `dotnet test` and validate live end-to-end dictation in an external IDE window.
            """);
        item1.SetVariant(OutputMode.Polish, "In Svaram, ensure that the hands-free shortcut Quick Dictation feature works reliably across Windows 11 and uses the single-model Gemini 3.5 Flash-Lite pipeline.");
        item1.SetVariant(OutputMode.KeyPoints,
            """
            • Verify Svaram hands-free Quick Dictation shortcut on Windows 11.
            • Enforce single-model Gemini 3.5 Flash-Lite processing pipeline.
            • Guarantee low-latency auto-paste at the active cursor.
            """);

        var item2 = new DictationRecord
        {
            Timestamp = now.AddMinutes(-15),
            DurationSeconds = 9.2,
            ActiveMode = OutputMode.SmartContextual,
            TargetAppName = "Slack",
            OriginalTranscript = "hey team i just tested svaram on windows with quick dictation and the gemini 3.5 flash lite response is super fast",
            LatencyMs = 510
        };
        item2.SetVariant(OutputMode.SmartContextual, "Hey team, I just tested Svaram on Windows with Quick Dictation. The Gemini 3.5 Flash-Lite response is fast!");

        var item3 = new DictationRecord
        {
            Timestamp = now.AddHours(-1),
            DurationSeconds = 22.0,
            ActiveMode = OutputMode.Formal,
            TargetAppName = "Outlook",
            OriginalTranscript = "hi team please find the update on svaram we have enabled smart contextual dictation on windows using gemini 3.5 flash lite everything is running smoothly and ready for release best regards",
            LatencyMs = 640
        };
        item3.SetVariant(OutputMode.Formal,
            """
            Hi Team,

            Please find the latest update regarding Svaram. We have enabled Smart Contextual dictation across Windows using the Gemini 3.5 Flash-Lite pipeline.

            Everything is operating smoothly and is ready for release.

            Best regards,
            """);

        var item4 = new DictationRecord
        {
            Timestamp = now.AddHours(-2),
            DurationSeconds = 6.5,
            ActiveMode = OutputMode.Direct,
            TargetAppName = "Windows Terminal",
            OriginalTranscript = "dotnet test windows/Svaram.slnx -c Release",
            LatencyMs = 380
        };
        item4.SetVariant(OutputMode.Direct, "dotnet test windows/Svaram.slnx -c Release");

        var item5 = new DictationRecord
        {
            Timestamp = now.AddHours(-4),
            DurationSeconds = 14.0,
            ActiveMode = OutputMode.Polish,
            TargetAppName = "Obsidian",
            OriginalTranscript = "svaram turns spoken thoughts into structured prompts using gemini 3.5 flash lite while keeping resident memory low on windows laptops",
            LatencyMs = 590
        };
        item5.SetVariant(OutputMode.Polish, "Svaram turns spoken thoughts into structured prompts using Gemini 3.5 Flash-Lite while keeping resident memory low on Windows laptops.");

        return [item1, item2, item3, item4, item5];
    }

    public void Dispose()
    {
        _statusResetCts?.Cancel();
        _statusResetCts?.Dispose();
        _activeProcessingCts?.Cancel();
        _activeProcessingCts?.Dispose();
        _retentionSweepCts?.Cancel();
        _retentionSweepCts?.Dispose();
        _pendingContextCts?.Cancel();
        _pendingContextCts?.Dispose();
        foreach (CancellationTokenSource cts in _activeTransformTokens.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }
        _activeTransformTokens.Clear();
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? prop = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(prop);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
