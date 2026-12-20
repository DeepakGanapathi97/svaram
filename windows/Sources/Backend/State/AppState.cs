using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.Stores;
using Svaram.SystemServices;

namespace Svaram.State;

/// <summary>Coordinates application preferences, history/usage persistence, voice session lifecycle, and floating pill state.</summary>
// macOS: AppState
public sealed partial class AppState : ObservableObject, IDisposable
{
    /// <summary>Duration in seconds recording continues after stop so trailing syllables are not clipped.</summary>
    // macOS: AppState.defaultStopTailPaddingSeconds
    public const double DefaultStopTailPaddingSeconds = PipelineDefaults.DefaultStopTailPaddingSeconds;

    /// <summary>Maximum time in seconds quitting waits for in-flight dictations to finish delivering.</summary>
    // macOS: AppState.quitDeferralTimeoutSeconds
    public const double QuitDeferralTimeoutSeconds = PipelineDefaults.QuitDeferralTimeoutSeconds;

    // Windows: Initial/reset empty context uses empty AppName so UI labels use "Active App" while compose normalizes to "Windows".
    private static readonly ActiveAppContext EmptyWindowsContext = new(appName: string.Empty);

    private readonly ISettingsStore _settingsStore;
    private readonly HistoryStore _historyStore;
    private readonly UsageStore _usageStore;
    private readonly DictionaryStore _dictionaryStore;
    private readonly StudioDraftStore _studioDraftStore;
    private readonly IGeminiClient _geminiClient;
    private readonly ISecretStore _secretStore;
    private readonly ILocalModelStore _localModelStore;
    private readonly bool _ownsLocalModelStore;
    private readonly ILocalEngineSupervisor _localEngineSupervisor;
    private readonly bool _ownsLocalEngineSupervisor;
    private readonly IOllamaFormatterService _ollamaFormatter;
    private readonly bool _ownsOllamaFormatter;
    private readonly IAudioCapture _audioCapture;
    private readonly IAudioEncoder _audioEncoder;
    private readonly ISoundCues _soundCues;
    private readonly IHotkeySource _hotkeySource;
    private readonly IContextReader _contextReader;
    private readonly ITextInserter _textInserter;
    private readonly IClipboard _clipboard;
    private readonly IForegroundWatcher _foregroundWatcher;
    private readonly IProcessInfo _processInfo;
    private readonly TimeProvider _timeProvider;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IExchangeRateService? _exchangeRateService;
    private readonly bool _ownsExchangeRateService;
    private readonly bool _enableSystemMonitors;
    private readonly Action<StateLogEvent>? _logSink;

    private readonly CancellationTokenSource _disposeCts = new();
    private readonly Lock _processingLock = new();
    private readonly Lock _storageTaskLock = new();
    private readonly Lock _transformLock = new();
    private readonly SemaphoreSlim _historySaveGate = new(1, 1);
    private readonly SemaphoreSlim _usageSaveGate = new(1, 1);
    private readonly SemaphoreSlim _studioDraftSaveGate = new(1, 1);
    private readonly HashSet<Guid> _inFlightProcessingRunIds = [];
    private readonly HashSet<Task> _pendingStorageTasks = [];
    private readonly Dictionary<Guid, CancellationTokenSource> _activeTransformCts = [];
    private readonly Dictionary<Guid, Guid> _activeTransformTokens = [];
    private readonly HashSet<Guid> _transformingRecordIds = [];

    private TaskCompletionSource _allDictationsIdleTcs = CreateCompletedIdleTcs();

    private bool _isStartingSession;
    private bool _isFinishingSession;
    private Guid? _currentVoiceSessionId;
    private Guid? _activeProcessingRunId;
    private Guid? _enhancingRecordId;
    private Guid? _activeEnhanceTargetId;
    private Guid? _activeEnhanceRunId;
    private Task? _activeProcessingTask;
    private Task? _micPermissionTask;
    private Task<ActiveAppContext?>? _contextCaptureTask;
    private readonly Lock _statusResetLock = new();
    private CancellationTokenSource? _statusResetCts;
    private Task? _statusResetTask;
    private CancellationTokenSource? _contextCaptureCts;
    private CancellationTokenSource? _prewarmKeepaliveCts;
    private CancellationTokenSource? _micPermissionCts;
    private CancellationTokenSource? _startSessionCts;
    private CancellationTokenSource? _tailPaddingCts;
    private CancellationTokenSource? _studioDraftSaveCts;
    private CancellationTokenSource? _copiedResetCts;
    private Task? _copiedResetTask;
    private CancellationTokenSource? _studioCopiedResetCts;
    private CancellationTokenSource? _quickFormatCts;
    private CancellationTokenSource? _activeProcessingCts;
    private bool _disposed;

    /// <summary>Initializes an <see cref="AppState"/> coordinator with all platform, store, AI, audio, and clock dependencies injected.</summary>
    public AppState(
        ISettingsStore settingsStore,
        HistoryStore historyStore,
        UsageStore usageStore,
        DictionaryStore dictionaryStore,
        StudioDraftStore studioDraftStore,
        IGeminiClient geminiClient,
        IAudioCapture audioCapture,
        IAudioEncoder audioEncoder,
        ISoundCues soundCues,
        IHotkeySource hotkeySource,
        IContextReader contextReader,
        ITextInserter textInserter,
        IClipboard clipboard,
        IForegroundWatcher foregroundWatcher,
        IProcessInfo processInfo,
        TimeProvider timeProvider,
        IUiDispatcher uiDispatcher,
        bool enableSystemMonitors = true,
        Action<StateLogEvent>? logSink = null,
        IExchangeRateService? exchangeRateService = null,
        ISecretStore? secretStore = null,
        ILocalModelStore? localModelStore = null,
        ILocalEngineSupervisor? localEngineSupervisor = null,
        IOllamaFormatterService? ollamaFormatter = null)
    {
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        _usageStore = usageStore ?? throw new ArgumentNullException(nameof(usageStore));
        _dictionaryStore = dictionaryStore ?? throw new ArgumentNullException(nameof(dictionaryStore));
        _studioDraftStore = studioDraftStore ?? throw new ArgumentNullException(nameof(studioDraftStore));
        _geminiClient = geminiClient ?? throw new ArgumentNullException(nameof(geminiClient));
        _secretStore = secretStore ?? new InMemorySecretStore();
        if (localModelStore is not null)
        {
            _localModelStore = localModelStore;
            _ownsLocalModelStore = false;
        }
        else if (enableSystemMonitors)
        {
            _localModelStore = new LocalModelStore(new StoragePaths(), discoverHuggingFaceCache: true);
            _ownsLocalModelStore = true;
        }
        else
        {
            _localModelStore = new NoOpLocalModelStore();
            _ownsLocalModelStore = false;
        }

        if (localEngineSupervisor is not null)
        {
            _localEngineSupervisor = localEngineSupervisor;
            _ownsLocalEngineSupervisor = false;
        }
        else if (enableSystemMonitors)
        {
            _localEngineSupervisor = new LocalEngineSupervisor(timeProvider: timeProvider ?? TimeProvider.System);
            _ownsLocalEngineSupervisor = true;
        }
        else
        {
            _localEngineSupervisor = new NoOpLocalEngineSupervisor();
            _ownsLocalEngineSupervisor = false;
        }

        if (ollamaFormatter is not null)
        {
            _ollamaFormatter = ollamaFormatter;
            _ownsOllamaFormatter = false;
        }
        else if (enableSystemMonitors)
        {
            _ollamaFormatter = new OllamaFormatterService();
            _ownsOllamaFormatter = true;
        }
        else
        {
            _ollamaFormatter = new NoOpOllamaFormatterService();
            _ownsOllamaFormatter = false;
        }

        _audioCapture = audioCapture ?? throw new ArgumentNullException(nameof(audioCapture));
        _audioEncoder = audioEncoder ?? throw new ArgumentNullException(nameof(audioEncoder));
        _soundCues = soundCues ?? throw new ArgumentNullException(nameof(soundCues));
        _hotkeySource = hotkeySource ?? throw new ArgumentNullException(nameof(hotkeySource));
        _contextReader = contextReader ?? throw new ArgumentNullException(nameof(contextReader));
        _textInserter = textInserter ?? throw new ArgumentNullException(nameof(textInserter));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _foregroundWatcher = foregroundWatcher ?? throw new ArgumentNullException(nameof(foregroundWatcher));
        _processInfo = processInfo ?? throw new ArgumentNullException(nameof(processInfo));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _uiDispatcher = uiDispatcher ?? throw new ArgumentNullException(nameof(uiDispatcher));
        _enableSystemMonitors = enableSystemMonitors;
        _logSink = logSink;
        if (exchangeRateService is not null)
        {
            _exchangeRateService = exchangeRateService;
            _ownsExchangeRateService = false;
        }
        else if (enableSystemMonitors)
        {
            _exchangeRateService = new DefaultExchangeRateService(_timeProvider);
            _ownsExchangeRateService = true;
        }

        StopTailPaddingSeconds = enableSystemMonitors ? DefaultStopTailPaddingSeconds : 0.0;

        StartVoiceSessionCommand = new RelayCommand(() => StartVoiceSession(locked: true));
        FinishVoiceSessionCommand = new RelayCommand(FinishVoiceSession);
        CancelVoiceSessionCommand = new RelayCommand(CancelVoiceSession);
        ToggleVoiceSessionFromUiCommand = new RelayCommand(ToggleVoiceSessionFromUi);
        RetryLastFailedDictationCommand = new RelayCommand(RetryLastFailedDictation, () => CanRetryLastDictation);
        PreviewFloatingPillCommand = new RelayCommand(() => PreviewFloatingPill());
        ClearStudioDraftCommand = new RelayCommand(ClearStudioDraft, () => StudioDraft.Length > 0);
        CopyStudioDraftCommand = new RelayCommand(CopyStudioDraft, () => !string.IsNullOrWhiteSpace(StudioDraft));
        FormatStudioDraftCommand = new RelayCommand(FormatStudioDraft, () => !IsQuickTransforming && !string.IsNullOrWhiteSpace(StudioDraft));
        ToggleStudioDictationCommand = new RelayCommand(ToggleStudioDictation);
        CreateCardFromQuickTextCommand = new RelayCommand(CreateCardFromQuickText, () => !IsQuickTransforming && !string.IsNullOrWhiteSpace(QuickComposeText));
        FlushStudioDraftCommand = new RelayCommand(FlushStudioDraft);
        NavigateToShortcutSettingsCommand = new RelayCommand(NavigateToShortcutSettings);
        NavigateToUsageSettingsCommand = new RelayCommand(NavigateToUsageSettings);
        VerifyAndSaveApiKeyCommand = new RelayCommand(VerifyAndSaveApiKey);
        PasteApiKeyFromClipboardCommand = new RelayCommand(PasteApiKeyFromClipboard);
        ReplaceApiKeyCommand = new RelayCommand(ReplaceApiKey);
        RefreshLocalEngineStatusesCommand = new RelayCommand(RefreshLocalEngineStatuses);
        RefreshOllamaModelsCommand = new RelayCommand(RefreshOllamaModels);
        SelectModelCommand = new RelayCommand<string>(modelId => SelectModel(modelId));
        RefreshExchangeRateCommand = new RelayCommand(() => RefreshExchangeRate(force: true));
        ResetUsageCommand = new RelayCommand(ResetUsage);
        ClearHistoryCommand = new RelayCommand(ClearHistory);
        OpenSetupCommand = new RelayCommand(OpenSetup);
        CompleteSetupCommand = new RelayCommand(CompleteSetup);
        AddDictionaryTermFromUiCommand = new RelayCommand(AddDictionaryTermFromUi);
        RemoveDictionaryTermCommand = new RelayCommand<string>(RemoveDictionaryTerm);

        HydrateSettingsFromStore(notify: false);
        BindHotkeyCallbacks();
        BindAudioCallbacks();

        if (enableSystemMonitors)
        {
            _audioCapture.RefreshPermissionState();
            _foregroundWatcher.StartMonitoring();
            ScheduleMidnightUsageRefresh();
            StartRetentionSweepTimer();
        }
    }

    /// <summary>Gets the command that starts a locked voice session.</summary>
    public IRelayCommand StartVoiceSessionCommand { get; }

    /// <summary>Gets the command that finishes the active voice session.</summary>
    public IRelayCommand FinishVoiceSessionCommand { get; }

    /// <summary>Gets the command that cancels the active session or processing run.</summary>
    public IRelayCommand CancelVoiceSessionCommand { get; }

    /// <summary>Gets the command that toggles a UI-initiated voice session.</summary>
    public IRelayCommand ToggleVoiceSessionFromUiCommand { get; }

    /// <summary>Gets the command that retries the last failed dictation held in memory.</summary>
    public IRelayCommand RetryLastFailedDictationCommand { get; }

    /// <summary>Gets the command that briefly previews the floating pill.</summary>
    public IRelayCommand PreviewFloatingPillCommand { get; }

    /// <summary>Gets the command that clears Studio's draft and selection.</summary>
    public IRelayCommand ClearStudioDraftCommand { get; }

    /// <summary>Gets the command that copies the trimmed Studio draft to the clipboard.</summary>
    public IRelayCommand CopyStudioDraftCommand { get; }

    /// <summary>Gets the command that formats Studio's selection or whole draft using the active mode.</summary>
    public IRelayCommand FormatStudioDraftCommand { get; }

    /// <summary>Gets the command that starts, cancels, or finishes a Studio dictation.</summary>
    public IRelayCommand ToggleStudioDictationCommand { get; }

    /// <summary>Gets the command that turns <see cref="QuickComposeText"/> into a transcript card.</summary>
    public IRelayCommand CreateCardFromQuickTextCommand { get; }

    /// <summary>Gets the command that flushes Studio's draft to disk immediately.</summary>
    public IRelayCommand FlushStudioDraftCommand { get; }

    /// <summary>Gets the command that switches to Preferences and scrolls to shortcut settings.</summary>
    public IRelayCommand NavigateToShortcutSettingsCommand { get; }

    /// <summary>Gets the command that switches to Preferences and scrolls to usage settings.</summary>
    public IRelayCommand NavigateToUsageSettingsCommand { get; }

    /// <summary>Gets the command that verifies <see cref="ApiKey"/> against Gemini and saves valid keys securely.</summary>
    public IRelayCommand VerifyAndSaveApiKeyCommand { get; }

    /// <summary>Gets the command that reads the clipboard into <see cref="ApiKey"/>.</summary>
    public IRelayCommand PasteApiKeyFromClipboardCommand { get; }

    /// <summary>Gets the command that clears the saved Gemini API key so a new one can be entered.</summary>
    public IRelayCommand ReplaceApiKeyCommand { get; }

    /// <summary>Gets the command that refreshes open-source catalog downloads and local helper status.</summary>
    public IRelayCommand RefreshLocalEngineStatusesCommand { get; }

    /// <summary>Gets the command that queries installed models from the configured loopback Ollama server.</summary>
    public IRelayCommand RefreshOllamaModelsCommand { get; }

    /// <summary>Gets the command that selects a transcription-capable Gemini model identifier.</summary>
    public IRelayCommand<string> SelectModelCommand { get; }

    /// <summary>Gets the command that forces a live USD-to-INR exchange rate refresh.</summary>
    public IRelayCommand RefreshExchangeRateCommand { get; }

    /// <summary>Gets the command that clears usage history totals.</summary>
    public IRelayCommand ResetUsageCommand { get; }

    /// <summary>Gets the command that clears all saved transcript history.</summary>
    public IRelayCommand ClearHistoryCommand { get; }

    /// <summary>Gets the command that opens the onboarding Setup view.</summary>
    public IRelayCommand OpenSetupCommand { get; }

    /// <summary>Gets the command that completes Setup and switches to Studio.</summary>
    public IRelayCommand CompleteSetupCommand { get; }

    /// <summary>Gets the command that adds <see cref="NewDictionaryWord"/> to the dictionary.</summary>
    public IRelayCommand AddDictionaryTermFromUiCommand { get; }

    /// <summary>Gets the command that removes the supplied dictionary term.</summary>
    public IRelayCommand<string> RemoveDictionaryTermCommand { get; }

    /// <summary>Loads persisted settings, history, usage events, vocabulary, and Studio draft from disk.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        HistoryLoadResult historyLoad = await _historyStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        UsageLoadResult usageLoad = await _usageStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        string studioDraft = await _studioDraftStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> terms = _dictionaryStore.LoadTerms();

        HistoryRetentionOption retention = _settingsStore.GetHistoryRetention();
        IReadOnlyList<DictationRecord> prunedHistory = _historyStore.PurgeExpired(
            historyLoad.Records,
            retention,
            out bool expiredPurged);

        await _uiDispatcher.InvokeAsync(() =>
        {
            HydrateSettingsFromStore(notify: true);
            _dictionaryTerms = terms;
            OnPropertyChanged(nameof(DictionaryTerms));

            History = prunedHistory;
            UsageHistory = usageLoad.Events;

            _isLoadingStudioDraft = true;
            try
            {
                StudioDraft = studioDraft;
            }
            finally
            {
                _isLoadingStudioDraft = false;
            }
        }, cancellationToken).ConfigureAwait(false);

        if (historyLoad.NeedsSave || expiredPurged)
        {
            await _historyStore.SaveAsync(prunedHistory, cancellationToken).ConfigureAwait(false);
        }

        if (usageLoad.NeedsSave)
        {
            await _usageStore.SaveAsync(usageLoad.Events, cancellationToken).ConfigureAwait(false);
        }

        _audioCapture.RefreshPermissionState();
        await _uiDispatcher.InvokeAsync(() =>
        {
            if (!_disposed)
            {
                RefreshCatalogModels();
                OnPropertyChanged(nameof(IsMicrophonePermissionGranted));
                OnPropertyChanged(nameof(SetupSteps));
                if (_enableSystemMonitors)
                {
                    RefreshExchangeRate(force: false);
                    _ = _localEngineSupervisor.UpdateUnloadTimeoutAsync(_engineUnloadTimeout);
                }
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnbindHotkeyCallbacks();
        UnbindAudioCallbacks();

        CancelStatusReset();
        CancelAndDispose(ref _contextCaptureCts);
        CancelAndDispose(ref _prewarmKeepaliveCts);
        CancelAndDispose(ref _micPermissionCts);
        CancelAndDispose(ref _startSessionCts);
        CancelAndDispose(ref _tailPaddingCts);
        CancelAndDispose(ref _studioDraftSaveCts);
        CancelCopiedRecordReset();
        CancelAndDispose(ref _studioCopiedResetCts);
        CancelAndDispose(ref _quickFormatCts);
        CancelAndDispose(ref _shortcutSavedResetCts);
        _hotkeySource.EndShortcutCapture();
        DisposeMidnightRefreshTimer();
        DisposeRetentionSweepTimer();
        CancelAndDispose(ref _exchangeRateCts);
        CancelAndDispose(ref _apiKeyVerificationCts);
        DisposeLocalEngineResourcesOnDispose();
        CancelAllTransformTasksOnDispose();

        if (_ownsExchangeRateService && _exchangeRateService is IDisposable disposableFx)
        {
            disposableFx.Dispose();
        }

        if (_ownsLocalModelStore && _localModelStore is IDisposable disposableModelStore)
        {
            disposableModelStore.Dispose();
        }

        if (_ownsLocalEngineSupervisor && _localEngineSupervisor is IDisposable disposableSupervisor)
        {
            disposableSupervisor.Dispose();
        }

        if (_ownsOllamaFormatter && _ollamaFormatter is IDisposable disposableOllama)
        {
            disposableOllama.Dispose();
        }

        using (_processingLock.EnterScope())
        {
            CancelAndDispose(ref _activeProcessingCts);
            _inFlightProcessingRunIds.Clear();
            _allDictationsIdleTcs.TrySetResult();
        }

        try
        {
            _disposeCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _disposeCts.Dispose();
    }

    private void HydrateSettingsFromStore(bool notify)
    {
        _settingsStore.PurgeDeprecatedKeys();
        _selectedModelId = _settingsStore.GetSelectedModelId();
        _selectedMode = _settingsStore.GetSelectedMode();
        _promptStructurePreset = _settingsStore.GetPromptStructurePreset();
        _selectedHotkey = _settingsStore.GetSelectedHotkey();
        _customHotkey = _settingsStore.GetCustomHotkey();
        _autoPasteIntoActiveApp = _settingsStore.GetAutoPaste();
        _restoreClipboardAfterPaste = _settingsStore.GetRestoreClipboard();
        _showFloatingPill = _settingsStore.GetShowFloatingPill();
        _showDailyStatistics = _settingsStore.GetShowDailyStatistics();
        _appearance = _settingsStore.GetAppearance();
        _hasCompletedSetup = _settingsStore.GetHasCompletedSetup();
        _hasDictatedOnce = _settingsStore.GetHasDictatedOnce();
        _historyRetention = _settingsStore.GetHistoryRetention();
        _customPrompts = _settingsStore.GetCustomPrompts();
        _selectedModePresets = _settingsStore.GetSelectedModePresets();
        _dictionaryTerms = _settingsStore.GetDictionaryTerms();
        _selectedCurrency = _settingsStore.GetSelectedCurrency();
        _usdToInrRate = _settingsStore.GetUsdToInrRate();

        _selectedLocalAsrModelId = _settingsStore.GetSelectedLocalAsrModelId();
        _selectedLocalLlmModelId = _settingsStore.GetSelectedLocalLlmModelId();
        _engineUnloadTimeout = _settingsStore.GetEngineUnloadTimeout();
        _showAllCatalogModels = _settingsStore.GetShowAllCatalogModels();
        _ollamaBaseUrl = _settingsStore.GetOllamaBaseUrl();
        _ollamaModelName = _settingsStore.GetOllamaModelName();

        string? storedKey = _secretStore.LoadApiKey();
        _apiKey = storedKey?.Trim() ?? string.Empty;
        _isApiKeySaved = !string.IsNullOrWhiteSpace(_apiKey);
        if (_isApiKeySaved)
        {
            _apiKeyVerificationState = ApiKeyVerificationState.Valid(0);
        }
        else if (_apiKeyVerificationState.IsValid)
        {
            _apiKeyVerificationState = ApiKeyVerificationState.Idle;
        }

        if (_settingsStore.TryGetTranscriptionSource(out TranscriptionSource savedSource))
        {
            _transcriptionSource = savedSource;
        }
        else if (!string.IsNullOrWhiteSpace(_apiKey) || !_enableSystemMonitors)
        {
            _transcriptionSource = TranscriptionSource.GeminiCloud;
        }
        else
        {
            _transcriptionSource = TranscriptionSource.LocalOpenSource;
        }

        _formatterSource = DefaultFormatter(
            _transcriptionSource,
            _settingsStore.TryGetFormatterSource(out FormatterSource storedFormatter)
                ? storedFormatter
                : null);

        _catalogModels = _localModelStore.LoadEntries(_showAllCatalogModels);
        _editingMode = _selectedMode;
        _draftInstructionText = Instruction(_selectedMode);
        _hotkeySource.SelectedHotkey = _selectedHotkey;
        _hotkeySource.CustomHotkey = _customHotkey;
        HydrateExchangeRateStatusFromStore();

        if (notify)
        {
            OnPropertyChanged(string.Empty);
        }
    }

    private void EmitLog(
        string eventName,
        long? durationMs = null,
        IReadOnlyDictionary<string, int>? stageTimingsMs = null,
        int? wordCount = null,
        int? statusCode = null)
    {
        _logSink?.Invoke(new StateLogEvent(eventName, durationMs, stageTimingsMs, wordCount, statusCode));
    }

    private static void CancelAndDispose(ref CancellationTokenSource? cts)
    {
        CancellationTokenSource? current = Interlocked.Exchange(ref cts, null);
        if (current is null)
        {
            return;
        }

        try
        {
            current.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        current.Dispose();
    }

    private static TaskCompletionSource CreateCompletedIdleTcs()
    {
        TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }
}
