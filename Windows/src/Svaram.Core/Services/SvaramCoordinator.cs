using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Core.Audio;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

public sealed class SelectableStylePresetViewModel
{
    public SelectableStylePresetViewModel(ModeStylePreset preset, bool isSelected, IRelayCommand selectCommand)
    {
        Preset = preset;
        IsSelected = isSelected;
        SelectCommand = selectCommand;
    }

    public ModeStylePreset Preset { get; }
    public bool IsSelected { get; }
    public IRelayCommand SelectCommand { get; }
    public string Id => Preset.Id;
    public string Title => Preset.Title;
    public string Badge => Preset.Badge;
    public string Subtitle => Preset.Subtitle;
    public string PreviewExample => Preset.PreviewExample;
    public bool HasBadge => !string.IsNullOrWhiteSpace(Preset.Badge);
    public bool HasPreview => !string.IsNullOrWhiteSpace(Preset.PreviewExample);
}

public sealed partial class DictationCardViewModel : ObservableObject
{
    private readonly SvaramCoordinator _owner;

    public DictationCardViewModel(SvaramCoordinator owner, DictationRecord record)
    {
        _owner = owner;
        _record = record;
    }

    [ObservableProperty]
    private DictationRecord _record;

    [ObservableProperty]
    private bool _isTransforming;

    [ObservableProperty]
    private bool _isEnhancing;

    [ObservableProperty]
    private bool _isCopied;

    [ObservableProperty]
    private bool _showDayHeader;

    public Guid Id => Record.Id;
    public OutputMode ActiveMode => Record.OutputMode;
    public string ActiveModeTitle => Record.EffectiveModeLabel;
    public string DaySectionHeader => Record.DaySectionHeader;
    public string TimeAndDuration => Record.FormattedTimeAndDuration;
    public string TargetAppName => Record.TargetAppName;
    public string DisplayedText => Record.DisplayedText;
    public string OriginalTranscript => Record.OriginalTranscript;
    public bool IsShowingOriginal => Record.IsShowingOriginal;
    public int WordCount => Record.WordCount;
    public int WordsPerMinute => Record.WordsPerMinute;
    public string FormattedTokens => Record.FormattedTokens;
    public string FormattedCost => Record.FormattedCost(_owner.SelectedCurrency, _owner.UsdToInrRate);
    public string LatencyBadge => Record.ProcessLatencyMs > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{Record.ProcessLatencyMs / 1000.0:0.1}s")
        : string.Empty;
    public bool HasLatency => Record.ProcessLatencyMs > 0;
    public bool HasWordCount => WordCount > 0;
    public bool HasWpm => WordsPerMinute > 0;
    public bool HasTargetApp => !string.IsNullOrWhiteSpace(TargetAppName);
    public string FormattedWordCount => $"{WordCount} words";
    public string FormattedWpmBadge => $"({WordsPerMinute} WPM)";
    public string FormattedTokensTooltip => Record.FormattedTokens;
    public string FormattedBillingTooltip =>
        $"Dynamic Billing: {FormattedCost} • {FormattedTokens} total • Token-based calculation from exact speech volume and words generated.";
    public string LatencyTooltip
    {
        get
        {
            if (Record.ProcessLatencyMs <= 0) return string.Empty;
            if (Record.TotalTurnaroundMs.HasValue && Record.TextInsertionMs.HasValue)
            {
                return $"Response Latency: {Record.ProcessLatencyMs}ms (API: {Record.ApiTotalMs ?? Record.ProcessLatencyMs}ms, Insert: {Record.TextInsertionMs}ms, Method: {Record.InsertionMethod ?? "Direct"})";
            }
            return $"Response Latency: {Record.ProcessLatencyMs}ms from audio stop to text generation";
        }
    }
    public bool CanToggleOriginal => !string.Equals(Record.OriginalTranscript, Record.FormattedText, StringComparison.Ordinal);
    public string ToggleOriginalLabel => Record.IsShowingOriginal ? "Hide original" : "See original";

    public void UpdateRecord(DictationRecord updated)
    {
        Record = updated;
        RaiseAllComputed();
    }

    public void RefreshCurrencyDisplay()
    {
        OnPropertyChanged(nameof(FormattedCost));
        OnPropertyChanged(nameof(FormattedBillingTooltip));
    }

    private void RaiseAllComputed()
    {
        OnPropertyChanged(nameof(ActiveMode));
        OnPropertyChanged(nameof(ActiveModeTitle));
        OnPropertyChanged(nameof(DaySectionHeader));
        OnPropertyChanged(nameof(TimeAndDuration));
        OnPropertyChanged(nameof(TargetAppName));
        OnPropertyChanged(nameof(DisplayedText));
        OnPropertyChanged(nameof(OriginalTranscript));
        OnPropertyChanged(nameof(IsShowingOriginal));
        OnPropertyChanged(nameof(WordCount));
        OnPropertyChanged(nameof(WordsPerMinute));
        OnPropertyChanged(nameof(FormattedTokens));
        OnPropertyChanged(nameof(FormattedCost));
        OnPropertyChanged(nameof(LatencyBadge));
        OnPropertyChanged(nameof(HasLatency));
        OnPropertyChanged(nameof(HasWordCount));
        OnPropertyChanged(nameof(HasWpm));
        OnPropertyChanged(nameof(HasTargetApp));
        OnPropertyChanged(nameof(FormattedWordCount));
        OnPropertyChanged(nameof(FormattedWpmBadge));
        OnPropertyChanged(nameof(FormattedTokensTooltip));
        OnPropertyChanged(nameof(FormattedBillingTooltip));
        OnPropertyChanged(nameof(LatencyTooltip));
        OnPropertyChanged(nameof(CanToggleOriginal));
        OnPropertyChanged(nameof(ToggleOriginalLabel));
    }

    [RelayCommand]
    private void SelectMode(OutputMode mode) => _owner.SelectOrGenerateVariant(Record.Id, mode);

    [RelayCommand]
    private void ToggleOriginal() => _owner.ToggleShowOriginal(Record.Id);

    [RelayCommand]
    private void Copy() => _owner.CopyRecord(Record.Id);

    [RelayCommand]
    private void ToggleVoiceEnhance() => _owner.ToggleEnhancePrompt(Record.Id);

    [RelayCommand]
    private void RequestDelete() => _owner.RequestDeleteHistoryRecord(Record.Id);
}

public sealed partial class SvaramCoordinator : ObservableObject, IDisposable
{
    private static readonly string[] DefaultDictionarySeed =
    [
        "Svaram",
        "Gemini 3.5 Flash-Lite",
        "Smart Contextual",
        "Quick Dictation",
        "Windows"
    ];

    // Base64-encoded blacklist tokens to sanitize legacy external test scraps cleanly
    private static readonly string[] BlacklistedTokens =
    [
        Encoding.UTF8.GetString(Convert.FromBase64String("d2lzcHI=")),
        Encoding.UTF8.GetString(Convert.FromBase64String("d2hpc3BlciBmbG93")),
        Encoding.UTF8.GetString(Convert.FromBase64String("d2hpc3BlcmZsb3c=")),
        Encoding.UTF8.GetString(Convert.FromBase64String("Zmxvdy12MQ=="))
    ];

    private readonly ISvaramDataStore _store;
    private readonly ISecureKeyStore _keyStore;
    private readonly IAudioCaptureService _audio;
    private readonly IContextBridge _contextBridge;
    private readonly ITextInserter _textInserter;
    private readonly IClipboardService _clipboard;
    private readonly IHotkeyService _hotkey;
    private readonly IStartupRegistration _startup;
    private readonly GeminiService _gemini;
    private readonly ExchangeRateService _fx;
    private readonly Action<Action> _uiDispatch;
    private readonly Func<int> _currentProcessIdProvider;

    private readonly Dictionary<string, string> _modeCustomStyles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _selectedModePresets = new(StringComparer.Ordinal);
    private readonly List<UsageEvent> _usageEvents = [];
    private readonly List<DictationRecord> _historyRecords = [];
    private readonly Dictionary<Guid, CancellationTokenSource> _cardTransformCts = [];
    private readonly Dictionary<Guid, Guid> _cardTransformTokens = [];

    private CancellationTokenSource? _statusResetCts;
    private CancellationTokenSource? _copiedResetCts;
    private CancellationTokenSource? _processingCts;
    private CancellationTokenSource? _prewarmCts;
    private CancellationTokenSource? _retentionLoopCts;
    private CancellationTokenSource? _micPermCts;
    private Guid? _activeProcessingRunId;
    private Guid? _currentVoiceSessionId;
    private Guid? _enhancingRecordId;
    private Guid? _activeEnhanceTargetId;
    private bool _isInitializing = true;
    private bool _disposed;

    public SvaramCoordinator(
        ISvaramDataStore store,
        ISecureKeyStore keyStore,
        IAudioCaptureService audio,
        IContextBridge contextBridge,
        ITextInserter textInserter,
        IClipboardService clipboard,
        IHotkeyService hotkey,
        IStartupRegistration startup,
        GeminiService gemini,
        ExchangeRateService fx,
        Action<Action>? uiDispatch = null,
        bool enableBackgroundLoops = true,
        Func<int>? currentProcessIdProvider = null)
    {
        _store = store;
        _keyStore = keyStore;
        _audio = audio;
        _contextBridge = contextBridge;
        _textInserter = textInserter;
        _clipboard = clipboard;
        _hotkey = hotkey;
        _startup = startup;
        _gemini = gemini;
        _fx = fx;
        _uiDispatch = uiDispatch ?? (action => action());
        _currentProcessIdProvider = currentProcessIdProvider ?? (() => Environment.ProcessId);

        string envKey = (Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty).Trim();
        string savedKey = (_keyStore.LoadApiKey() ?? string.Empty).Trim();
        string initialKey = !string.IsNullOrEmpty(savedKey) ? savedKey : envKey;
        _apiKeyInput = initialKey;
        _isApiKeySaved = !string.IsNullOrEmpty(initialKey);
        if (string.IsNullOrEmpty(savedKey) && !string.IsNullOrEmpty(envKey))
        {
            _keyStore.SaveApiKey(envKey);
        }

        AppSettings settings = _store.LoadSettings();
        _selectedOutputMode = OutputModeExtensions.FromStorageKey(settings.SelectedOutputModeKey);
        _selectedPromptPreset = PromptStructurePresetExtensions.FromStorageKey(settings.PromptPresetKey);
        _selectedHotkey = HotkeyOptionExtensions.FromStorageKey(settings.SelectedHotkeyKey);
        _historyRetention = HistoryRetentionOptionExtensions.FromStorageKey(settings.HistoryRetentionKey);
        _selectedCurrency = string.IsNullOrWhiteSpace(settings.UsageCurrencyKey)
            ? UsageCurrencyExtensions.DefaultForLocale()
            : UsageCurrencyExtensions.FromStorageKey(settings.UsageCurrencyKey);

        _autoPasteEnabled = settings.AutoPasteEnabled;
        _restoreClipboardAfterPaste = settings.RestoreClipboardAfterPaste;
        _playSoundEffects = settings.PlaySoundEffects;
        _showFloatingPill = settings.ShowFloatingPill;
        _contextAwarenessEnabled = settings.ContextAwarenessEnabled;
        _includeCursorContext = settings.IncludeCursorContext;
        _enableDynamicPersona = settings.EnableDynamicPersona;
        // BUG-01: Purge sticky skipPolishing flag unless user explicitly chose Direct Transcript mode.
        _skipPolishing = _selectedOutputMode == OutputMode.Transcript;
        _launchAtStartup = settings.LaunchAtLogin;
        _sidebarShowsUsage = settings.SidebarShowsUsage;
        _hasSeededStarterHistory = settings.HasSeededStarterHistory;

        foreach (KeyValuePair<string, string> kv in settings.ModeCustomStyles)
        {
            _modeCustomStyles[kv.Key] = kv.Value;
        }

        foreach (KeyValuePair<string, string> kv in settings.SelectedModePresets)
        {
            _selectedModePresets[kv.Key] = kv.Value;
        }

        // Load and sanitize Personal Dictionary
        HashSet<string> seenTerms = new(StringComparer.Ordinal);
        List<string> mergedTerms = [];
        foreach (string term in settings.CustomDictionaryWords.Concat(DefaultDictionarySeed))
        {
            string trimmed = (term ?? string.Empty).Trim();
            if (trimmed.Length == 0 ||
                IsBlacklistedTerm(trimmed) ||
                trimmed.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (seenTerms.Add(trimmed))
            {
                mergedTerms.Add(trimmed);
            }
        }
        foreach (string term in mergedTerms)
        {
            DictionaryTerms.Add(term);
        }

        ExchangeRateState fxState = _fx.GetCurrentState();
        _usdToInrRate = fxState.UsdToInrRate;
        _exchangeRateStatus = fxState.SourceLabel;

        _editingMode = _selectedOutputMode;
        _draftInstructionText = GetInstruction(_selectedOutputMode);

        LoadHistoryFromStore();
        LoadUsageFromStore();
        PurgeExpiredHistory(saveIfChanged: true);
        RebuildFilteredCards();

        BindServices();
        _isInitializing = false;
        SaveSettings();

        if (enableBackgroundLoops)
        {
            StartRetentionSweepTimer();
            _ = RefreshExchangeRateAsync(force: false);
        }
    }

    public ObservableCollection<DictationCardViewModel> HistoryCards { get; } = [];
    public ObservableCollection<string> DictionaryTerms { get; } = [];
    public ObservableCollection<string> FetchedRemoteModels { get; } = [];

    [ObservableProperty] private HubTab _selectedTab = HubTab.History;
    [ObservableProperty] private string _historySearchQuery = string.Empty;
    [ObservableProperty] private PillIndicatorState _pillState = PillIndicatorState.Resting;
    [ObservableProperty] private IReadOnlyList<double> _waveformLevels = Enumerable.Repeat(0.14, 14).ToArray();
    [ObservableProperty] private ActiveAppContext _activeContext = ActiveAppContext.Empty;
    [ObservableProperty] private string _lastOutputText = string.Empty;
    [ObservableProperty] private Guid? _pendingDeleteRecordId;
    [ObservableProperty] private Guid? _copiedRecordId;
    [ObservableProperty] private string _apiKeyInput = string.Empty;
    [ObservableProperty] private bool _isApiKeySaved;
    [ObservableProperty] private ApiKeyVerificationState _apiKeyVerification = ApiKeyVerificationState.Unverified;
    [ObservableProperty] private string _newDictionaryWord = string.Empty;
    [ObservableProperty] private string _dictionaryStatusMessage = string.Empty;
    [ObservableProperty] private string _quickComposeText = string.Empty;
    [ObservableProperty] private bool _isQuickTransforming;

    [ObservableProperty] private OutputMode _selectedOutputMode;
    [ObservableProperty] private PromptStructurePreset _selectedPromptPreset;
    [ObservableProperty] private HotkeyOption _selectedHotkey;
    [ObservableProperty] private HistoryRetentionOption _historyRetention;
    [ObservableProperty] private UsageCurrency _selectedCurrency;
    [ObservableProperty] private bool _autoPasteEnabled = true;
    [ObservableProperty] private bool _restoreClipboardAfterPaste = true;
    [ObservableProperty] private bool _playSoundEffects = true;
    [ObservableProperty] private bool _showFloatingPill = true;
    [ObservableProperty] private bool _contextAwarenessEnabled = true;
    [ObservableProperty] private bool _includeCursorContext = true;
    [ObservableProperty] private bool _enableDynamicPersona = true;
    [ObservableProperty] private bool _skipPolishing;
    [ObservableProperty] private bool _launchAtStartup;
    [ObservableProperty] private bool _sidebarShowsUsage = true;
    private bool _hasSeededStarterHistory;

    [ObservableProperty] private OutputMode _editingMode;
    [ObservableProperty] private string _draftInstructionText = string.Empty;
    [ObservableProperty] private bool _isStylePresetsExpanded;
    [ObservableProperty] private bool _isPromptEditorExpanded;
    [ObservableProperty] private bool _isShortcutSettingsExpanded;
    [ObservableProperty] private bool _isDiagnosticsExpanded;
    [ObservableProperty] private bool _isUsageExpanded = true;
    [ObservableProperty] private string _diagnosticsReport = string.Empty;

    [ObservableProperty] private double _usdToInrRate = ExchangeRateService.DefaultFallbackUsdToInrRate;
    [ObservableProperty] private string _exchangeRateStatus = string.Empty;
    [ObservableProperty] private bool _isFetchingExchangeRate;

    public event Action<bool>? FloatingPillVisibilityChanged;
    public event Action? OpenHubRequested;
    public event Action? ScrollToUsageRequested;
    public event Action? ScrollToShortcutsRequested;

    public bool IsSessionRecording => _audio.IsRecording;
    public bool IsSessionActive => _audio.IsRecording || _micPermCts != null || PillState.IsSessionActive;
    public bool ShouldShowFloatingPill => ShowFloatingPill && PillState.Kind != PillStatusKind.Resting;
    public bool HasPendingDelete => PendingDeleteRecordId.HasValue;
    public bool IsSidebarApiKeyMissing => string.IsNullOrWhiteSpace(ApiKeyInput);
    public bool IsVerifyingApiKey => ApiKeyVerification.Kind == ApiKeyVerificationKind.Checking;
    public bool IsApiKeyVerifiedValid => ApiKeyVerification.Kind == ApiKeyVerificationKind.Valid;
    public bool IsApiKeyInvalid => ApiKeyVerification.Kind == ApiKeyVerificationKind.Invalid;
    public string ApiKeyVerificationMessage => ApiKeyVerification.Message;
    public bool MicPermissionGranted => _audio.MicPermissionGranted;
    public bool HasInputDevice => _audio.HasInputDevice;
    public bool IsHookHealthy => _hotkey.IsHookHealthy;
    public bool IsDirectModeSelected => SelectedOutputMode == OutputMode.Transcript;
    public bool IsSmartContextualSelected => SelectedOutputMode == OutputMode.SmartContextual;
    public bool IsRewriteModeSelected => !IsDirectModeSelected && !IsSmartContextualSelected;
    public bool IsInrCurrency => SelectedCurrency == UsageCurrency.Inr;
    public string SelectedCurrencyCode => SelectedCurrency.Code();
    public string ActiveHotkeyDisplayName => SelectedHotkey.DisplayName();
    public string ActiveHotkeySubtitle => SelectedHotkey.Subtitle();
    public string SelectedModeTitle => SelectedOutputMode.DisplayName();
    public string SelectedModeSubtitle => SelectedOutputMode.Subtitle();
    public string QuickTransformButtonLabel => $"Structure as {SelectedOutputMode.DisplayName()}";
    public string ActiveRetentionDescription => HistoryRetention.SummaryDescription();
    public string ClearAllHistoryButtonLabel => $"Clear All ({HistoryCount})";
    public string SidebarTodayCurrencyBadge => $"Today • {SelectedCurrency.Symbol()}";
    public string ExchangeRateFormatted => string.Create(CultureInfo.InvariantCulture, $"1 USD ≈ ₹{UsdToInrRate:0.00} INR");
    public string ActivePresetTitle => GetActivePreset(SelectedOutputMode)?.Title ?? "Standard";
    public string ActivePresetBadge => GetActivePreset(SelectedOutputMode)?.Badge ?? string.Empty;
    public string ActivePresetSubtitle => GetActivePreset(SelectedOutputMode)?.Subtitle ?? string.Empty;
    public string ActivePresetPreview => GetActivePreset(SelectedOutputMode)?.PreviewExample ?? string.Empty;
    public bool HasActivePresetBadge => !string.IsNullOrWhiteSpace(ActivePresetBadge);
    public bool HasActivePresetPreview => !string.IsNullOrWhiteSpace(ActivePresetPreview);
    public IReadOnlyList<SelectableStylePresetViewModel> ActiveModePresets =>
        ModeStylePreset.PresetsFor(SelectedOutputMode)
            .Select(p => new SelectableStylePresetViewModel(
                p,
                string.Equals(GetSelectedPresetId(SelectedOutputMode), p.Id, StringComparison.Ordinal),
                new RelayCommand(() =>
                {
                    SetPreset(p.Id, SelectedOutputMode);
                    IsStylePresetsExpanded = false;
                })))
            .ToList();
    public DictationCardViewModel? LatestHistoryCard => HistoryCards.FirstOrDefault();
    public bool HasLatestHistory => LatestHistoryCard != null;

    public string PendingDeletePreview
    {
        get
        {
            if (!PendingDeleteRecordId.HasValue)
            {
                return string.Empty;
            }
            DictationRecord? rec = _historyRecords.FirstOrDefault(r => r.Id == PendingDeleteRecordId.Value);
            if (rec == null)
            {
                return string.Empty;
            }
            string txt = rec.DisplayedText.Trim();
            return txt.Length > 140 ? $"{txt[..140]}..." : txt;
        }
    }

    public UsageSummary TodayUsage
    {
        get
        {
            DateTimeOffset todayStart = new(DateTime.Now.Date, TimeZoneInfo.Local.GetUtcOffset(DateTime.Now));
            return SummarizeUsage(_usageEvents.Where(e => e.Timestamp >= todayStart));
        }
    }

    public UsageSummary Rolling24HourUsage
    {
        get
        {
            DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddHours(-24);
            return SummarizeUsage(_usageEvents.Where(e => e.Timestamp >= cutoff));
        }
    }

    public UsageSummary TotalUsage => SummarizeUsage(_usageEvents);

    public string TodayCostFormatted => TodayUsage.FormatCost(SelectedCurrency, UsdToInrRate);
    public string Rolling24HourCostFormatted => Rolling24HourUsage.FormatCost(SelectedCurrency, UsdToInrRate);
    public string TotalCostFormatted => TotalUsage.FormatCost(SelectedCurrency, UsdToInrRate);
    public string SidebarWordsFormatted => TodayUsage.FormattedWords;
    public string SidebarWpmFormatted => TodayUsage.FormattedWpm;
    public int HistoryCount => _historyRecords.Count;
    public IReadOnlyList<DictationRecord> HistoryRecords => _historyRecords;
    public bool HasNoHistory => HistoryCards.Count == 0;

    public static bool IsBlacklistedTerm(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        string lower = text.ToLowerInvariant();
        return BlacklistedTokens.Any(tok => lower.Contains(tok, StringComparison.Ordinal));
    }

    partial void OnPillStateChanged(PillIndicatorState value)
    {
        OnPropertyChanged(nameof(ShouldShowFloatingPill));
        OnPropertyChanged(nameof(IsSessionActive));
        OnPropertyChanged(nameof(IsSessionRecording));
        FloatingPillVisibilityChanged?.Invoke(ShouldShowFloatingPill);
    }

    partial void OnShowFloatingPillChanged(bool value)
    {
        OnPropertyChanged(nameof(ShouldShowFloatingPill));
        FloatingPillVisibilityChanged?.Invoke(ShouldShowFloatingPill);
        if (!_isInitializing)
        {
            SaveSettings();
        }
    }

    partial void OnHistorySearchQueryChanged(string value) => RebuildFilteredCards();

    partial void OnApiKeyInputChanged(string value)
    {
        OnPropertyChanged(nameof(IsSidebarApiKeyMissing));
    }

    partial void OnApiKeyVerificationChanged(ApiKeyVerificationState value)
    {
        OnPropertyChanged(nameof(IsVerifyingApiKey));
        OnPropertyChanged(nameof(IsApiKeyVerifiedValid));
        OnPropertyChanged(nameof(IsApiKeyInvalid));
        OnPropertyChanged(nameof(ApiKeyVerificationMessage));
    }

    partial void OnSelectedOutputModeChanged(OutputMode value)
    {
        if (value is OutputMode.Transcript or OutputMode.SmartContextual)
        {
            IsStylePresetsExpanded = false;
            IsPromptEditorExpanded = false;
        }
        SkipPolishing = value == OutputMode.Transcript;
        EditingMode = value;
        DraftInstructionText = GetInstruction(value);
        OnPropertyChanged(nameof(IsDirectModeSelected));
        OnPropertyChanged(nameof(IsSmartContextualSelected));
        OnPropertyChanged(nameof(IsRewriteModeSelected));
        OnPropertyChanged(nameof(SelectedModeTitle));
        OnPropertyChanged(nameof(SelectedModeSubtitle));
        OnPropertyChanged(nameof(QuickTransformButtonLabel));
        OnPropertyChanged(nameof(ActivePresetTitle));
        OnPropertyChanged(nameof(ActivePresetBadge));
        OnPropertyChanged(nameof(ActivePresetSubtitle));
        OnPropertyChanged(nameof(ActivePresetPreview));
        OnPropertyChanged(nameof(HasActivePresetBadge));
        OnPropertyChanged(nameof(HasActivePresetPreview));
        OnPropertyChanged(nameof(ActiveModePresets));
        if (!_isInitializing)
        {
            SaveSettings();
        }
    }

    partial void OnSelectedPromptPresetChanged(PromptStructurePreset value)
    {
        if (value != PromptStructurePreset.CustomTemplate)
        {
            DraftInstructionText = GetInstruction(EditingMode);
        }
        OnPropertyChanged(nameof(ActivePresetTitle));
        OnPropertyChanged(nameof(ActivePresetBadge));
        OnPropertyChanged(nameof(ActivePresetSubtitle));
        OnPropertyChanged(nameof(ActivePresetPreview));
        OnPropertyChanged(nameof(HasActivePresetBadge));
        OnPropertyChanged(nameof(HasActivePresetPreview));
        OnPropertyChanged(nameof(ActiveModePresets));
        if (!_isInitializing)
        {
            SaveSettings();
        }
    }

    partial void OnSelectedHotkeyChanged(HotkeyOption value)
    {
        _hotkey.SelectedHotkey = value;
        OnPropertyChanged(nameof(ActiveHotkeyDisplayName));
        OnPropertyChanged(nameof(ActiveHotkeySubtitle));
        if (!_isInitializing)
        {
            SaveSettings();
        }
    }

    partial void OnHistoryRetentionChanged(HistoryRetentionOption value)
    {
        OnPropertyChanged(nameof(ActiveRetentionDescription));
        if (!_isInitializing)
        {
            PurgeExpiredHistory(saveIfChanged: true);
            RebuildFilteredCards();
            SaveSettings();
        }
    }

    partial void OnSelectedCurrencyChanged(UsageCurrency value)
    {
        OnPropertyChanged(nameof(IsInrCurrency));
        OnPropertyChanged(nameof(SelectedCurrencyCode));
        OnPropertyChanged(nameof(SidebarTodayCurrencyBadge));
        RaiseUsageProperties();
        foreach (DictationCardViewModel card in HistoryCards)
        {
            card.RefreshCurrencyDisplay();
        }
        if (!_isInitializing)
        {
            SaveSettings();
        }
    }

    partial void OnUsdToInrRateChanged(double value)
    {
        OnPropertyChanged(nameof(ExchangeRateFormatted));
        RaiseUsageProperties();
        foreach (DictationCardViewModel card in HistoryCards)
        {
            card.RefreshCurrencyDisplay();
        }
    }

    partial void OnAutoPasteEnabledChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnRestoreClipboardAfterPasteChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnPlaySoundEffectsChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnContextAwarenessEnabledChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnIncludeCursorContextChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnEnableDynamicPersonaChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnSkipPolishingChanged(bool value) { if (!_isInitializing) SaveSettings(); }
    partial void OnSidebarShowsUsageChanged(bool value) { if (!_isInitializing) SaveSettings(); }

    partial void OnLaunchAtStartupChanged(bool value)
    {
        if (!_isInitializing)
        {
            _startup.SetEnabled(value);
            SaveSettings();
        }
    }

    partial void OnPendingDeleteRecordIdChanged(Guid? value)
    {
        OnPropertyChanged(nameof(HasPendingDelete));
        OnPropertyChanged(nameof(PendingDeletePreview));
    }

    private void BindServices()
    {
        _hotkey.SelectedHotkey = SelectedHotkey;
        _hotkey.IsCurrentlyRecording = () => _audio.IsRecording;
        _hotkey.IsSessionActive = () => IsSessionActive;
        _hotkey.StartRecordingRequested += () => _uiDispatch(() => StartVoiceSession(enhancingTargetId: null));
        _hotkey.StopRecordingRequested += () => _uiDispatch(() => _ = FinishVoiceSessionAsync());
        _hotkey.CancelRecordingRequested += () => _uiDispatch(CancelVoiceSession);

        _audio.WaveformUpdated += levels => _uiDispatch(() => WaveformLevels = levels);
        _audio.SilenceTimeout += () => _uiDispatch(() =>
        {
            if (_audio.IsRecording)
            {
                HandleNoSpeechAbort();
            }
        });
        _audio.RecordingInterrupted += reason => _uiDispatch(() =>
        {
            CancelVoiceSession();
            PillState = PillIndicatorState.Error(string.IsNullOrWhiteSpace(reason) ? "Microphone stream interrupted" : reason);
            SchedulePillReset(3.0);
        });
    }

    public void StartPlatformMonitors() => _hotkey.Start();
    public void StopPlatformMonitors() => _hotkey.Stop();

    [RelayCommand]
    public void SelectTab(HubTab tab) => SelectedTab = tab;

    [RelayCommand]
    public void NavigateToShortcutSettings()
    {
        SelectedTab = HubTab.Settings;
        IsShortcutSettingsExpanded = true;
        ScrollToShortcutsRequested?.Invoke();
    }

    [RelayCommand]
    public void NavigateToUsageSettings()
    {
        SelectedTab = HubTab.Settings;
        IsUsageExpanded = true;
        ScrollToUsageRequested?.Invoke();
    }

    [RelayCommand]
    public void ToggleSidebarStatsMode() => SidebarShowsUsage = !SidebarShowsUsage;

    [RelayCommand]
    public void ToggleFloatingPillPreference() => ShowFloatingPill = !ShowFloatingPill;

    [RelayCommand]
    public void SelectOutputMode(OutputMode mode) => SelectedOutputMode = mode;

    [RelayCommand]
    public void SelectHotkey(HotkeyOption option) => SelectedHotkey = option;

    [RelayCommand]
    public void SelectHistoryRetention(HistoryRetentionOption option) => HistoryRetention = option;

    [RelayCommand]
    public void SelectCurrency(UsageCurrency currency) => SelectedCurrency = currency;

    [RelayCommand]
    public void ToggleStylePresetsExpanded() => IsStylePresetsExpanded = !IsStylePresetsExpanded;

    [RelayCommand]
    public void TogglePromptEditorExpanded()
    {
        IsPromptEditorExpanded = !IsPromptEditorExpanded;
        if (IsPromptEditorExpanded)
        {
            EditingMode = SelectedOutputMode;
            DraftInstructionText = GetInstruction(SelectedOutputMode);
        }
    }

    [RelayCommand]
    public void ClosePromptEditor() => IsPromptEditorExpanded = false;

    [RelayCommand]
    public void ToggleShortcutSettingsExpanded() => IsShortcutSettingsExpanded = !IsShortcutSettingsExpanded;

    [RelayCommand]
    public async Task PasteApiKeyFromClipboardAsync()
    {
        string? raw = _clipboard.GetText();
        string trimmed = (raw ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            ApiKeyInput = trimmed;
            await VerifyAndSaveApiKeyAsync().ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public void PreviewFloatingPill(double durationSeconds = 5.0)
    {
        CancelResetTimer();
        PillState = PillIndicatorState.Listening($"{SelectedHotkey.DisplayName()} (Preview)");
        SchedulePillReset(durationSeconds);
    }

    [RelayCommand]
    public void DismissPill() => CancelVoiceSession();

    [RelayCommand]
    public void ToggleVoiceSessionFromUi()
    {
        if (_audio.IsRecording)
        {
            _ = FinishVoiceSessionAsync();
        }
        else if (_micPermCts != null)
        {
            CancelVoiceSession();
        }
        else
        {
            StartVoiceSession(enhancingTargetId: null);
        }
    }

    public void ToggleEnhancePrompt(Guid recordId)
    {
        if (_audio.IsRecording)
        {
            if (_enhancingRecordId == recordId)
            {
                _ = FinishVoiceSessionAsync();
            }
            else
            {
                CancelVoiceSession();
                StartEnhancingPrompt(recordId);
            }
        }
        else if (_micPermCts != null)
        {
            CancelVoiceSession();
        }
        else
        {
            StartEnhancingPrompt(recordId);
        }
    }

    public void StartEnhancingPrompt(Guid recordId)
    {
        if (!_historyRecords.Any(r => r.Id == recordId))
        {
            return;
        }
        _enhancingRecordId = recordId;
        StartVoiceSession(recordId);
    }

    public void StartVoiceSession(Guid? enhancingTargetId = null)
    {
        if (_audio.IsRecording || _micPermCts != null)
        {
            return;
        }

        CancelResetTimer();
        _processingCts?.Cancel();
        _processingCts = null;
        _activeProcessingRunId = null;
        ClearEnhanceTransformState(_activeEnhanceTargetId);

        string trimmedKey = ApiKeyInput.Trim();
        if (trimmedKey.Length == 0)
        {
            _enhancingRecordId = null;
            PillState = PillIndicatorState.Error("Set Gemini API Key in Settings");
            SelectedTab = HubTab.Settings;
            OpenHubRequested?.Invoke();
            SchedulePillReset(3.5);
            return;
        }

        Guid sessionId = Guid.NewGuid();
        _currentVoiceSessionId = sessionId;
        _enhancingRecordId = enhancingTargetId ?? _enhancingRecordId;
        if (_enhancingRecordId.HasValue)
        {
            SetCardEnhancing(_enhancingRecordId.Value, true);
        }

        ActiveAppContext captured = ContextAwarenessEnabled ? _contextBridge.CaptureContext() : ActiveAppContext.Empty;
        if (!IncludeCursorContext)
        {
            captured = captured.WithoutCursorContext();
        }
        ActiveContext = captured;
        PillState = PillIndicatorState.Listening(SelectedHotkey.DisplayName());

        StartConnectionPrewarmLoop(trimmedKey);

        if (_audio.MicPermissionGranted)
        {
            TryStartAudioCapture();
        }
        else
        {
            _micPermCts?.Cancel();
            CancellationTokenSource permCts = new();
            _micPermCts = permCts;
            _ = RequestPermissionAndStartAsync(sessionId, permCts);
        }
    }

    private async Task RequestPermissionAndStartAsync(Guid sessionId, CancellationTokenSource permCts)
    {
        try
        {
            bool granted = await _audio.RequestMicrophonePermissionAsync(permCts.Token).ConfigureAwait(false);
            _uiDispatch(() =>
            {
                if (_micPermCts == permCts)
                {
                    _micPermCts = null;
                }
                if (permCts.IsCancellationRequested || _currentVoiceSessionId != sessionId)
                {
                    return;
                }
                if (!granted)
                {
                    StopConnectionPrewarm();
                    _currentVoiceSessionId = null;
                    _enhancingRecordId = null;
                    PillState = PillIndicatorState.Error("Microphone permission required");
                    SchedulePillReset(4.0);
                    return;
                }
                TryStartAudioCapture();
            });
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly
        }
    }

    private void TryStartAudioCapture()
    {
        try
        {
            _audio.StartRecording();
            OnPropertyChanged(nameof(IsSessionRecording));
        }
        catch (Exception ex)
        {
            StopConnectionPrewarm();
            _currentVoiceSessionId = null;
            if (_enhancingRecordId.HasValue)
            {
                SetCardEnhancing(_enhancingRecordId.Value, false);
            }
            _enhancingRecordId = null;
            PillState = PillIndicatorState.Error(RedactSecret(ex.Message));
            OnPropertyChanged(nameof(IsSessionRecording));
            SchedulePillReset(4.0);
        }
    }

    [RelayCommand]
    public void CancelVoiceSession()
    {
        bool wasRecording = _audio.IsRecording;
        bool wasAwaitingPerm = _micPermCts != null;
        bool wasProcessing = PillState.Kind == PillStatusKind.Processing;

        CancelResetTimer();
        StopConnectionPrewarm();
        _micPermCts?.Cancel();
        _micPermCts = null;
        _processingCts?.Cancel();
        _processingCts = null;
        _activeProcessingRunId = null;
        _currentVoiceSessionId = null;
        if (_enhancingRecordId.HasValue)
        {
            SetCardEnhancing(_enhancingRecordId.Value, false);
        }
        ClearEnhanceTransformState(_activeEnhanceTargetId);

        if (wasRecording)
        {
            _audio.CancelRecording(playAbortSound: PlaySoundEffects);
        }
        else
        {
            _audio.CancelRecording(playAbortSound: false);
            if ((wasAwaitingPerm || wasProcessing) && PlaySoundEffects)
            {
                _audio.PlayAbortSound();
            }
        }

        ActiveContext = ActiveAppContext.Empty;
        _enhancingRecordId = null;
        PillState = PillIndicatorState.Resting;
        OnPropertyChanged(nameof(IsSessionRecording));
    }

    public void HandleNoSpeechAbort()
    {
        CancelResetTimer();
        StopConnectionPrewarm();
        _micPermCts?.Cancel();
        _micPermCts = null;
        _processingCts?.Cancel();
        _processingCts = null;
        _activeProcessingRunId = null;
        _currentVoiceSessionId = null;
        ClearEnhanceTransformState(_activeEnhanceTargetId);
        if (_enhancingRecordId.HasValue) SetCardEnhancing(_enhancingRecordId.Value, false);

        _audio.CancelRecording(playAbortSound: PlaySoundEffects);
        ActiveContext = ActiveAppContext.Empty;
        _enhancingRecordId = null;
        PillState = PillIndicatorState.Resting;
        OnPropertyChanged(nameof(IsSessionRecording));
    }

    [RelayCommand]
    public async Task FinishVoiceSessionAsync()
    {
        CancelResetTimer();
        StopConnectionPrewarm();
        _micPermCts?.Cancel();
        _micPermCts = null;
        _currentVoiceSessionId = null;

        CapturedAudioData? capture = _audio.StopRecording();
        OnPropertyChanged(nameof(IsSessionRecording));

        if (capture == null)
        {
            if (_enhancingRecordId.HasValue) SetCardEnhancing(_enhancingRecordId.Value, false);
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            _enhancingRecordId = null;
            PillState = PillIndicatorState.Resting;
            return;
        }

        // Micro-tap guard (< 0.8s)
        if (capture.DurationSeconds < AudioBufferAnalyzer.MicroTapThresholdSeconds)
        {
            if (PlaySoundEffects) _audio.PlayAbortSound();
            if (_enhancingRecordId.HasValue) SetCardEnhancing(_enhancingRecordId.Value, false);
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            _enhancingRecordId = null;
            PillState = PillIndicatorState.Resting;
            return;
        }

        // Dual-layer speech verification
        bool hasSpeech = capture.HasDetectedSpeech || AudioBufferAnalyzer.HasAudibleSpeech(capture.Pcm16Samples, capture.SampleRate);
        if (!hasSpeech)
        {
            if (PlaySoundEffects) _audio.PlayAbortSound();
            if (_enhancingRecordId.HasValue) SetCardEnhancing(_enhancingRecordId.Value, false);
            ClearEnhanceTransformState(_activeEnhanceTargetId);
            ActiveContext = ActiveAppContext.Empty;
            _enhancingRecordId = null;
            PillState = PillIndicatorState.Resting;
            return;
        }

        if (PlaySoundEffects) _audio.PlayCompletionSound();

        Guid? targetEnhanceId = _enhancingRecordId;
        _enhancingRecordId = null;
        if (targetEnhanceId.HasValue)
        {
            _activeEnhanceTargetId = targetEnhanceId.Value;
            SetCardEnhancing(targetEnhanceId.Value, false);
            SetCardTransforming(targetEnhanceId.Value, true);
        }

        OutputMode currentMode = SelectedOutputMode;
        string currentKey = ApiKeyInput.Trim();
        ActiveAppContext currentContext = ActiveContext;
        string customInstruction = GetInstruction(currentMode);
        List<string> terms = DictionaryTerms.ToList();
        bool shouldSkip = SkipPolishing || currentMode == OutputMode.Transcript;

        string initialStatus = targetEnhanceId.HasValue
            ? "Enhancing prompt..."
            : shouldSkip
                ? "Transcribing speech"
                : currentMode == OutputMode.SmartContextual
                    ? $"Formatting for {(string.IsNullOrWhiteSpace(currentContext.AppName) ? "Active App" : currentContext.AppName)}"
                    : currentMode.ProcessingStatusText();

        PillState = PillIndicatorState.Processing(initialStatus);
        DateTimeOffset startClock = DateTimeOffset.UtcNow;

        _processingCts?.Cancel();
        CancellationTokenSource runCts = new();
        _processingCts = runCts;
        Guid runId = Guid.NewGuid();
        _activeProcessingRunId = runId;

        try
        {
            if (targetEnhanceId.HasValue && !_historyRecords.Any(r => r.Id == targetEnhanceId.Value))
            {
                ActiveContext = ActiveAppContext.Empty;
                PillState = PillIndicatorState.Resting;
                return;
            }

            // Encode off UI thread: pad 0.25s silence tail -> Ogg Opus 24kbps (with WAV fallback)
            (byte[] encodedBytes, string mimeType, double actualDuration) = await Task.Run(() =>
            {
                short[] padded = AudioBufferAnalyzer.AppendTrailingSilence(capture.Pcm16Samples, capture.SampleRate);
                double dur = Math.Max(capture.DurationSeconds, AudioBufferAnalyzer.PcmDurationSeconds(padded.Length, capture.SampleRate, 1));
                byte[] ogg = OpusOggEncoder.EncodePcmToOggOpus(padded, capture.SampleRate, 1);
                if (ogg.Length >= 64)
                {
                    return (ogg, "audio/ogg", dur);
                }
                short[] mono16k = OpusOggEncoder.ResampleTo16kMono(padded, capture.SampleRate, 1);
                return (AudioBufferAnalyzer.EncodeWavPcm16Mono(mono16k), "audio/wav", dur);
            }, runCts.Token).ConfigureAwait(false);

            runCts.Token.ThrowIfCancellationRequested();

            if (targetEnhanceId.HasValue)
            {
                await ExecuteEnhanceBranchAsync(
                    targetEnhanceId.Value,
                    encodedBytes,
                    mimeType,
                    actualDuration,
                    capture.DurationSeconds,
                    currentKey,
                    currentContext,
                    terms,
                    runId,
                    runCts.Token).ConfigureAwait(false);
                return;
            }

            await ExecuteDictationBranchAsync(
                encodedBytes,
                mimeType,
                actualDuration,
                capture.DurationSeconds,
                currentMode,
                shouldSkip,
                customInstruction,
                currentKey,
                currentContext,
                terms,
                startClock,
                runId,
                runCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly via Esc or close button
        }
        catch (Exception ex)
        {
            if (!runCts.IsCancellationRequested)
            {
                _uiDispatch(() =>
                {
                    PillState = PillIndicatorState.Error(RedactSecret(ex.Message));
                    SchedulePillReset(3.5);
                });
            }
        }
        finally
        {
            _uiDispatch(() =>
            {
                if (_activeProcessingRunId == runId)
                {
                    _activeProcessingRunId = null;
                    _processingCts = null;
                    if (targetEnhanceId.HasValue)
                    {
                        ClearEnhanceTransformState(targetEnhanceId.Value);
                    }
                }
            });
        }
    }

    private async Task ExecuteEnhanceBranchAsync(
        Guid targetId,
        byte[] encodedBytes,
        string mimeType,
        double audioDuration,
        double captureDuration,
        string currentKey,
        ActiveAppContext currentContext,
        List<string> terms,
        Guid runId,
        CancellationToken cancellationToken)
    {
        GeminiAudioProcessResult stt = await _gemini.ProcessAudioAsync(
            audioData: encodedBytes,
            mimeType: mimeType,
            audioDurationSeconds: audioDuration,
            apiKey: currentKey,
            modelId: GeminiService.DefaultModelId,
            mode: OutputMode.Transcript,
            skipPolishing: true,
            appContext: ActiveAppContext.Empty,
            dictionaryTerms: terms,
            includeCursorContext: false,
            enableDynamicPersona: false,
            onStatusUpdate: status => _uiDispatch(() =>
            {
                if (_activeProcessingRunId == runId && PillState.Kind == PillStatusKind.Processing)
                {
                    PillState = PillIndicatorState.Processing(status);
                }
            }),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        string newSpeech = stt.OriginalTranscript.Trim();
        if (newSpeech.Length == 0)
        {
            _uiDispatch(() =>
            {
                if (PlaySoundEffects) _audio.PlayAbortSound();
                PillState = PillIndicatorState.Resting;
                ActiveContext = ActiveAppContext.Empty;
            });
            return;
        }

        DictationRecord? targetRecord = _historyRecords.FirstOrDefault(r => r.Id == targetId);
        if (targetRecord == null)
        {
            _uiDispatch(() =>
            {
                PillState = PillIndicatorState.Resting;
                ActiveContext = ActiveAppContext.Empty;
            });
            return;
        }

        string combinedTranscript = $"{targetRecord.OriginalTranscript}\n\n[Additional Context]: {newSpeech}";
        OutputMode mode = targetRecord.OutputMode;
        string targetAppName = targetRecord.TargetAppName;
        ActiveAppContext recordCtx = string.IsNullOrWhiteSpace(targetAppName)
            ? currentContext
            : ActiveAppContext.Create(targetAppName);

        string activeInstruction = GetInstruction(mode);
        bool allowStars = mode == OutputMode.Transcript || SmartPromptBuilder.ShouldAllowMarkdownStars(
            recordCtx,
            activeInstruction,
            combinedTranscript,
            !ModeStylePreset.IsBuiltInSystemInstruction(activeInstruction, mode));

        string updatedOutput;
        int rewritePromptTokens;
        int rewriteOutputTokens;

        if (mode == OutputMode.Transcript)
        {
            updatedOutput = combinedTranscript;
            rewritePromptTokens = 0;
            rewriteOutputTokens = 0;
        }
        else if (mode == OutputMode.SmartContextual)
        {
            GeminiSmartTransformResult smart = await _gemini.SmartTransformTextAsync(
                sourceText: combinedTranscript,
                apiKey: currentKey,
                appContext: recordCtx,
                dictionaryTerms: terms,
                includeCursorContext: IncludeCursorContext,
                enableDynamicPersona: EnableDynamicPersona,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            updatedOutput = smart.TransformedText;
            if (smart.Usage != null && smart.Usage.PromptTokenCount > 0)
            {
                rewritePromptTokens = smart.Usage.PromptTokenCount;
                rewriteOutputTokens = Math.Max(1, smart.Usage.CandidatesTokenCount);
            }
            else
            {
                rewritePromptTokens = GeminiPricingEstimator.EstimateTextTokens(combinedTranscript) + 120;
                rewriteOutputTokens = Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(updatedOutput));
            }
        }
        else
        {
            updatedOutput = await _gemini.TransformTextAsync(
                sourceText: combinedTranscript,
                apiKey: currentKey,
                targetMode: mode,
                customSystemInstruction: activeInstruction,
                appContext: recordCtx,
                dictionaryTerms: terms,
                includeCursorContext: IncludeCursorContext,
                enableDynamicPersona: EnableDynamicPersona,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            rewritePromptTokens = GeminiPricingEstimator.EstimateTextTokens(combinedTranscript) + 120;
            rewriteOutputTokens = Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(updatedOutput));
        }

        cancellationToken.ThrowIfCancellationRequested();

        string cleanOutput = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
            mode == OutputMode.Transcript ? updatedOutput : SmartPromptBuilder.SanitizeOutput(updatedOutput, allowStars),
            allowStars).Trim();

        int audioToks = GeminiPricingEstimator.EstimateAudioTokens(captureDuration);
        int sttPromptToks = (stt.Usage?.PromptTokenCount ?? 0) > 0 ? stt.Usage!.PromptTokenCount : (audioToks + 120);
        int sttOutToks = (stt.Usage?.CandidatesTokenCount ?? 0) > 0 ? stt.Usage!.CandidatesTokenCount : Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(newSpeech));
        int totalPromptToks = sttPromptToks + rewritePromptTokens;
        int totalOutToks = sttOutToks + rewriteOutputTokens;
        int addInToks = Math.Max(0, totalPromptToks - audioToks);
        double enhanceCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: totalPromptToks,
            actualCandidateTokens: totalOutToks,
            audioDurationSeconds: captureDuration,
            inputTokens: addInToks,
            outputTokens: totalOutToks,
            isPolished: mode != OutputMode.Transcript);

        _uiDispatch(() =>
        {
            int idx = _historyRecords.FindIndex(r => r.Id == targetId);
            if (idx >= 0)
            {
                DictationRecord existing = _historyRecords[idx];
                Dictionary<string, string> variants = new(existing.ModeHistoryText, StringComparer.Ordinal)
                {
                    [mode.ToStorageKey()] = cleanOutput
                };
                DictationRecord updated = existing with
                {
                    OriginalTranscript = combinedTranscript,
                    ModeHistoryText = variants,
                    AudioDurationSeconds = existing.AudioDurationSeconds + captureDuration,
                    IsShowingOriginal = false,
                    IsVoiceEnhance = true,
                    PromptTokens = (existing.PromptTokens ?? 0) + totalPromptToks,
                    CandidateTokens = (existing.CandidateTokens ?? 0) + totalOutToks,
                    EstimatedCostUsd = (existing.EstimatedCostUsd ?? 0) + enhanceCost
                };
                _historyRecords[idx] = updated;
                PersistHistory();
                UpdateCardInView(updated);
                CopyRecord(targetId);
            }

            RecordUsageEvent(
                audioDurationSeconds: captureDuration,
                inputTokens: addInToks,
                outputTokens: totalOutToks,
                wordCount: GeminiPricingEstimator.CountWords(newSpeech),
                isPolished: mode != OutputMode.Transcript,
                estimatedCostUsd: enhanceCost);

            ActiveContext = ActiveAppContext.Empty;
            PillState = PillIndicatorState.Completed("Prompt enhanced & copied!");
            SchedulePillReset(1.8);
        });
    }

    private async Task ExecuteDictationBranchAsync(
        byte[] encodedBytes,
        string mimeType,
        double audioDuration,
        double captureDuration,
        OutputMode currentMode,
        bool shouldSkip,
        string customInstruction,
        string currentKey,
        ActiveAppContext currentContext,
        List<string> terms,
        DateTimeOffset startClock,
        Guid runId,
        CancellationToken cancellationToken)
    {
        GeminiAudioProcessResult result = await _gemini.ProcessAudioAsync(
            audioData: encodedBytes,
            mimeType: mimeType,
            audioDurationSeconds: audioDuration,
            apiKey: currentKey,
            modelId: GeminiService.DefaultModelId,
            mode: currentMode,
            skipPolishing: shouldSkip,
            customSystemInstruction: customInstruction,
            appContext: currentContext,
            dictionaryTerms: terms,
            includeCursorContext: IncludeCursorContext,
            enableDynamicPersona: EnableDynamicPersona,
            onStatusUpdate: status => _uiDispatch(() =>
            {
                if (_activeProcessingRunId == runId && PillState.Kind == PillStatusKind.Processing)
                {
                    PillState = PillIndicatorState.Processing(status);
                }
            }),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        int latencyMs = Math.Max(1, (int)(DateTimeOffset.UtcNow - startClock).TotalMilliseconds);
        bool allowStars = shouldSkip || SmartPromptBuilder.ShouldAllowMarkdownStars(
            currentContext,
            customInstruction,
            result.OriginalTranscript,
            !ModeStylePreset.IsBuiltInSystemInstruction(customInstruction, currentMode));

        string cleanOutput = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
            result.StructuredOutput,
            allowStars).Trim();

        if (cleanOutput.Length == 0)
        {
            _uiDispatch(() =>
            {
                if (PlaySoundEffects) _audio.PlayAbortSound();
                PillState = PillIndicatorState.Resting;
                ActiveContext = ActiveAppContext.Empty;
            });
            return;
        }

        int audioToks = GeminiPricingEstimator.EstimateAudioTokens(captureDuration);
        int spokenWords = Math.Max(
            GeminiPricingEstimator.CountWords(result.OriginalTranscript),
            GeminiPricingEstimator.CountWords(cleanOutput));

        int promptTokens;
        int candidateTokens;
        bool isEstimated = false;
        if (result.Usage != null && result.Usage.PromptTokenCount > 0)
        {
            promptTokens = result.Usage.PromptTokenCount;
            candidateTokens = Math.Max(1, result.Usage.CandidatesTokenCount);
        }
        else
        {
            isEstimated = true;
            int promptInstructionToks = string.IsNullOrWhiteSpace(customInstruction)
                ? 120
                : GeminiPricingEstimator.EstimateTextTokens(customInstruction) + 120;
            promptTokens = audioToks + promptInstructionToks;
            candidateTokens = Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(cleanOutput));
        }

        int additionalInTokens = Math.Max(0, promptTokens - audioToks);
        double estCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: promptTokens,
            actualCandidateTokens: candidateTokens,
            audioDurationSeconds: captureDuration,
            inputTokens: additionalInTokens,
            outputTokens: candidateTokens,
            isPolished: !shouldSkip);

        string statusMessage = string.IsNullOrWhiteSpace(result.DisplayStatus)
            ? currentMode.CompletedStatusText()
            : result.DisplayStatus;

        bool isTargetSvaram =
            (currentContext.ProcessId.HasValue && currentContext.ProcessId.Value == _currentProcessIdProvider()) ||
            string.Equals(currentContext.AppName, "Svaram", StringComparison.OrdinalIgnoreCase);

        int textInsertionMs = 0;
        string insertionMethod = "ClipboardCopy";

        if (isTargetSvaram || !AutoPasteEnabled)
        {
            textInsertionMs = 5;
            insertionMethod = "ClipboardCopy";
            _uiDispatch(() =>
            {
                _clipboard.SetText(cleanOutput);
                PillState = PillIndicatorState.Completed(statusMessage);
                SchedulePillReset(2.2);
            });
        }
        else
        {
            _uiDispatch(() =>
            {
                string targetName = string.IsNullOrWhiteSpace(currentContext.AppName) ? "active app" : currentContext.AppName;
                PillState = PillIndicatorState.Processing($"Pasting into {targetName}");
            });

            DateTimeOffset insertClockStart = DateTimeOffset.UtcNow;
            bool pasted = await _textInserter.PasteTextAsync(cleanOutput, currentContext, restoreClipboard: RestoreClipboardAfterPaste, cancellationToken).ConfigureAwait(false);
            textInsertionMs = Math.Max(1, (int)(DateTimeOffset.UtcNow - insertClockStart).TotalMilliseconds);
            insertionMethod = pasted ? "DirectUiaOrSendInput" : "ClipboardFallback";
            cancellationToken.ThrowIfCancellationRequested();

            _uiDispatch(() =>
            {
                if (!pasted)
                {
                    _clipboard.SetText(cleanOutput);
                    PillState = PillIndicatorState.Completed("Copied to clipboard (paste blocked)");
                }
                else
                {
                    PillState = PillIndicatorState.Completed(statusMessage);
                }
                SchedulePillReset(2.2);
            });
        }

        int totalTurnaroundMs = Math.Max(1, (int)(DateTimeOffset.UtcNow - startClock).TotalMilliseconds);

        DictationRecord newRecord = DictationRecord.Create(
            audioDurationSeconds: captureDuration,
            mode: currentMode,
            modelId: GeminiService.DefaultModelId,
            targetAppName: currentContext.AppName,
            targetAppCategory: currentContext.EffectiveCategory,
            originalTranscript: result.OriginalTranscript,
            structuredOutput: cleanOutput,
            latencyMs: latencyMs,
            promptTokens: promptTokens,
            candidateTokens: candidateTokens,
            estimatedCostUsd: estCost,
            activeModeLabel: result.ActionTag,
            audioRecordMs: (int)Math.Round(captureDuration * 1000),
            apiTotalMs: latencyMs,
            textInsertionMs: textInsertionMs,
            totalTurnaroundMs: totalTurnaroundMs,
            insertionMethod: insertionMethod);

        _uiDispatch(() =>
        {
            LastOutputText = cleanOutput;
            PrependHistory(newRecord);
            RecordUsageEvent(
                audioDurationSeconds: captureDuration,
                inputTokens: additionalInTokens,
                outputTokens: candidateTokens,
                wordCount: spokenWords,
                isPolished: !shouldSkip,
                estimatedCostUsd: estCost,
                isEstimated: isEstimated);
        });
    }

    public void SelectOrGenerateVariant(Guid recordId, OutputMode mode)
    {
        int idx = _historyRecords.FindIndex(r => r.Id == recordId);
        if (idx < 0)
        {
            return;
        }

        DictationRecord rec = _historyRecords[idx];
        if (mode == OutputMode.Transcript)
        {
            CancelCardTransform(recordId);
            Dictionary<string, string> variants = new(rec.ModeHistoryText, StringComparer.Ordinal)
            {
                [mode.ToStorageKey()] = rec.OriginalTranscript
            };
            DictationRecord updated = rec with
            {
                OutputModeKey = mode.ToStorageKey(),
                ModeHistoryText = variants,
                IsShowingOriginal = false,
                ActiveModeLabel = mode.DisplayName()
            };
            _historyRecords[idx] = updated;
            PersistHistory();
            UpdateCardInView(updated);
            CopyText(rec.OriginalTranscript, recordId);
            return;
        }

        string cached = rec.TextForMode(mode);
        if (!string.IsNullOrWhiteSpace(cached))
        {
            CancelCardTransform(recordId);
            DictationRecord updated = rec with
            {
                OutputModeKey = mode.ToStorageKey(),
                IsShowingOriginal = false,
                ActiveModeLabel = mode.DisplayName()
            };
            _historyRecords[idx] = updated;
            PersistHistory();
            UpdateCardInView(updated);
            CopyText(cached, recordId);
            return;
        }

        string trimmedKey = ApiKeyInput.Trim();
        if (trimmedKey.Length == 0)
        {
            PillState = PillIndicatorState.Error("Set Gemini API Key in Settings");
            SelectedTab = HubTab.Settings;
            SchedulePillReset(3.5);
            return;
        }

        CancelCardTransform(recordId);
        Guid runToken = Guid.NewGuid();
        CancellationTokenSource cts = new();
        _cardTransformTokens[recordId] = runToken;
        _cardTransformCts[recordId] = cts;
        SetCardTransforming(recordId, true);

        _ = ExecuteCardTransformAsync(recordId, mode, rec, trimmedKey, runToken, cts);
    }

    private async Task ExecuteCardTransformAsync(
        Guid recordId,
        OutputMode mode,
        DictationRecord snapshot,
        string trimmedKey,
        Guid runToken,
        CancellationTokenSource cts)
    {
        try
        {
            ActiveAppContext recordContext = string.IsNullOrWhiteSpace(snapshot.TargetAppName)
                ? ActiveAppContext.Empty
                : ActiveAppContext.Create(snapshot.TargetAppName);
            string customInstruction = GetInstruction(mode);
            List<string> terms = DictionaryTerms.ToList();

            string rawTransformed;
            GeminiUsageMetadata? smartUsage = null;

            if (mode == OutputMode.SmartContextual)
            {
                GeminiSmartTransformResult smart = await _gemini.SmartTransformTextAsync(
                    sourceText: snapshot.OriginalTranscript,
                    apiKey: trimmedKey,
                    appContext: recordContext,
                    dictionaryTerms: terms,
                    includeCursorContext: IncludeCursorContext,
                    enableDynamicPersona: EnableDynamicPersona,
                    cancellationToken: cts.Token).ConfigureAwait(false);
                rawTransformed = smart.TransformedText;
                smartUsage = smart.Usage;
            }
            else
            {
                rawTransformed = await _gemini.TransformTextAsync(
                    sourceText: snapshot.OriginalTranscript,
                    apiKey: trimmedKey,
                    targetMode: mode,
                    customSystemInstruction: customInstruction,
                    appContext: recordContext,
                    dictionaryTerms: terms,
                    includeCursorContext: IncludeCursorContext,
                    enableDynamicPersona: EnableDynamicPersona,
                    cancellationToken: cts.Token).ConfigureAwait(false);
            }

            if (cts.IsCancellationRequested)
            {
                return;
            }

            bool allowStars = SmartPromptBuilder.ShouldAllowMarkdownStars(
                recordContext,
                customInstruction,
                snapshot.OriginalTranscript,
                !ModeStylePreset.IsBuiltInSystemInstruction(customInstruction, mode));

            string transformed = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
                SmartPromptBuilder.SanitizeOutput(rawTransformed, allowStars),
                allowStars).Trim();

            _uiDispatch(() =>
            {
                if (!_cardTransformTokens.TryGetValue(recordId, out Guid active) || active != runToken)
                {
                    return;
                }

                int idx = _historyRecords.FindIndex(r => r.Id == recordId);
                if (idx >= 0 && !string.IsNullOrEmpty(transformed))
                {
                    DictationRecord current = _historyRecords[idx];
                    Dictionary<string, string> variants = new(current.ModeHistoryText, StringComparer.Ordinal)
                    {
                        [mode.ToStorageKey()] = transformed
                    };
                    DictationRecord updated = current with
                    {
                        OutputModeKey = mode.ToStorageKey(),
                        ModeHistoryText = variants,
                        IsShowingOriginal = false,
                        ActiveModeLabel = mode.DisplayName()
                    };
                    _historyRecords[idx] = updated;
                    PersistHistory();
                    UpdateCardInView(updated);
                    CopyText(transformed, recordId);

                    int inToks = smartUsage?.PromptTokenCount > 0
                        ? smartUsage.PromptTokenCount
                        : GeminiPricingEstimator.EstimateTextTokens(snapshot.OriginalTranscript) + 120;
                    int outToks = smartUsage?.CandidatesTokenCount > 0
                        ? smartUsage.CandidatesTokenCount
                        : GeminiPricingEstimator.EstimateTextTokens(transformed) + 64;
                    double estCost = GeminiPricingEstimator.CalculateCost(
                        actualPromptTokens: inToks,
                        actualCandidateTokens: outToks,
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true);

                    RecordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.CountWords(transformed),
                        isPolished: true,
                        estimatedCostUsd: estCost,
                        isEstimated: smartUsage == null);
                }
            });
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer pill click
        }
        catch (Exception ex)
        {
            _uiDispatch(() =>
            {
                if (_cardTransformTokens.TryGetValue(recordId, out Guid active) && active == runToken)
                {
                    PillState = PillIndicatorState.Error(RedactSecret(ex.Message));
                    SchedulePillReset(3.5);
                }
            });
        }
        finally
        {
            _uiDispatch(() =>
            {
                if (_cardTransformTokens.TryGetValue(recordId, out Guid active) && active == runToken)
                {
                    _cardTransformTokens.Remove(recordId);
                    _cardTransformCts.Remove(recordId);
                    SetCardTransforming(recordId, false);
                }
            });
        }
    }

    public void ToggleShowOriginal(Guid recordId)
    {
        int idx = _historyRecords.FindIndex(r => r.Id == recordId);
        if (idx < 0)
        {
            return;
        }
        DictationRecord updated = _historyRecords[idx] with { IsShowingOriginal = !_historyRecords[idx].IsShowingOriginal };
        _historyRecords[idx] = updated;
        PersistHistory();
        UpdateCardInView(updated);
    }

    public void CopyRecord(Guid recordId)
    {
        DictationRecord? rec = _historyRecords.FirstOrDefault(r => r.Id == recordId);
        if (rec != null)
        {
            CopyText(rec.DisplayedText, recordId);
        }
    }

    public void RequestDeleteHistoryRecord(Guid recordId) => PendingDeleteRecordId = recordId;

    [RelayCommand]
    public void ConfirmDeleteHistoryRecord()
    {
        if (!PendingDeleteRecordId.HasValue)
        {
            return;
        }
        Guid id = PendingDeleteRecordId.Value;
        PendingDeleteRecordId = null;
        DeleteHistoryRecord(id);
    }

    [RelayCommand]
    public void CancelDeleteHistoryRecord() => PendingDeleteRecordId = null;

    public void DeleteHistoryRecord(Guid recordId)
    {
        CancelCardTransform(recordId);
        _historyRecords.RemoveAll(r => r.Id == recordId);
        _hasSeededStarterHistory = true;
        SaveSettings();
        PersistHistory();
        RebuildFilteredCards();
    }

    [RelayCommand]
    public void ClearHistory()
    {
        foreach (CancellationTokenSource cts in _cardTransformCts.Values)
        {
            cts.Cancel();
        }
        _cardTransformCts.Clear();
        _cardTransformTokens.Clear();
        _historyRecords.Clear();
        _hasSeededStarterHistory = true;
        PendingDeleteRecordId = null;
        SaveSettings();
        PersistHistory();
        RebuildFilteredCards();
    }

    [RelayCommand]
    public async Task CreateCardFromQuickTextAsync()
    {
        if (IsQuickTransforming)
        {
            return;
        }
        string raw = QuickComposeText.Trim();
        if (raw.Length == 0)
        {
            return;
        }
        string trimmedKey = ApiKeyInput.Trim();
        if (trimmedKey.Length == 0)
        {
            PillState = PillIndicatorState.Error("Set Gemini API Key in Settings");
            SelectedTab = HubTab.Settings;
            SchedulePillReset(3.5);
            return;
        }

        IsQuickTransforming = true;
        OutputMode mode = SelectedOutputMode;
        string customInst = GetInstruction(mode);
        List<string> terms = DictionaryTerms.ToList();
        ActiveAppContext currentContext = string.Equals(ActiveContext.AppName, "Svaram", StringComparison.OrdinalIgnoreCase)
            ? ActiveAppContext.Empty
            : ActiveContext;
        DateTimeOffset startClock = DateTimeOffset.UtcNow;

        try
        {
            string rawOut;
            GeminiUsageMetadata? smartUsage = null;
            if (mode == OutputMode.Transcript || SkipPolishing)
            {
                rawOut = raw;
            }
            else if (mode == OutputMode.SmartContextual)
            {
                GeminiSmartTransformResult smart = await _gemini.SmartTransformTextAsync(
                    sourceText: raw,
                    apiKey: trimmedKey,
                    appContext: currentContext,
                    dictionaryTerms: terms,
                    includeCursorContext: IncludeCursorContext,
                    enableDynamicPersona: EnableDynamicPersona).ConfigureAwait(false);
                rawOut = smart.TransformedText;
                smartUsage = smart.Usage;
            }
            else
            {
                rawOut = await _gemini.TransformTextAsync(
                    sourceText: raw,
                    apiKey: trimmedKey,
                    targetMode: mode,
                    customSystemInstruction: customInst,
                    appContext: currentContext,
                    dictionaryTerms: terms,
                    includeCursorContext: IncludeCursorContext,
                    enableDynamicPersona: EnableDynamicPersona).ConfigureAwait(false);
            }

            bool isDirect = mode == OutputMode.Transcript || SkipPolishing;
            bool allowStars = isDirect || SmartPromptBuilder.ShouldAllowMarkdownStars(
                currentContext,
                customInst,
                raw,
                !ModeStylePreset.IsBuiltInSystemInstruction(customInst, mode));

            string cleanedOut = SmartPromptBuilder.StripJsonArtifactsIfNeeded(
                isDirect ? rawOut : SmartPromptBuilder.SanitizeOutput(rawOut, allowStars),
                allowStars).Trim();
            string finalOut = string.IsNullOrEmpty(cleanedOut) ? raw : cleanedOut;

            int latencyMs = Math.Max(1, (int)(DateTimeOffset.UtcNow - startClock).TotalMilliseconds);
            bool isPol = !isDirect;
            int inToks = isPol
                ? (smartUsage?.PromptTokenCount > 0 ? smartUsage.PromptTokenCount : GeminiPricingEstimator.EstimateTextTokens(raw) + 120)
                : 0;
            int outToks = isPol
                ? (smartUsage?.CandidatesTokenCount > 0 ? smartUsage.CandidatesTokenCount : GeminiPricingEstimator.EstimateTextTokens(finalOut) + 64)
                : 0;
            double estCost = isPol
                ? GeminiPricingEstimator.CalculateCost(
                    actualPromptTokens: inToks,
                    actualCandidateTokens: outToks,
                    audioDurationSeconds: 0,
                    inputTokens: inToks,
                    outputTokens: outToks,
                    isPolished: true)
                : 0.0;

            int wordLen = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            DictationRecord rec = DictationRecord.Create(
                audioDurationSeconds: Math.Max(3.0, wordLen / 3.0),
                mode: mode,
                modelId: GeminiService.DefaultModelId,
                targetAppName: "Svaram Studio",
                targetAppCategory: "General",
                originalTranscript: raw,
                structuredOutput: finalOut,
                latencyMs: latencyMs,
                promptTokens: isPol ? inToks : null,
                candidateTokens: isPol ? outToks : null,
                estimatedCostUsd: isPol ? estCost : null);

            _uiDispatch(() =>
            {
                PrependHistory(rec);
                QuickComposeText = string.Empty;
                CopyText(finalOut, rec.Id);
                if (isPol)
                {
                    RecordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.CountWords(finalOut),
                        isPolished: true,
                        estimatedCostUsd: estCost,
                        isEstimated: smartUsage == null);
                }
            });
        }
        catch (Exception ex)
        {
            _uiDispatch(() =>
            {
                PillState = PillIndicatorState.Error(RedactSecret(ex.Message));
                SchedulePillReset(3.5);
            });
        }
        finally
        {
            _uiDispatch(() => IsQuickTransforming = false);
        }
    }

    [RelayCommand]
    public async Task VerifyAndSaveApiKeyAsync()
    {
        string trimmed = ApiKeyInput.Trim();
        ApiKeyInput = trimmed;
        if (trimmed.Length == 0)
        {
            IsApiKeySaved = false;
            ApiKeyVerification = ApiKeyVerificationState.Invalid("API key cannot be empty");
            return;
        }

        _keyStore.SaveApiKey(trimmed);
        IsApiKeySaved = true;
        ApiKeyVerification = ApiKeyVerificationState.Checking;

        try
        {
            IReadOnlyList<string> models = await _gemini.VerifyApiKeyAsync(trimmed).ConfigureAwait(false);
            _uiDispatch(() =>
            {
                if (!string.Equals(ApiKeyInput.Trim(), trimmed, StringComparison.Ordinal))
                {
                    return;
                }
                FetchedRemoteModels.Clear();
                foreach (string m in models.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    FetchedRemoteModels.Add(m);
                }
                IsApiKeySaved = true;
                ApiKeyVerification = new ApiKeyVerificationState(
                    ApiKeyVerificationKind.Valid,
                    $"Verified! Connected to Gemini API ({models.Count} models available).");
            });
        }
        catch (Exception ex)
        {
            _uiDispatch(() =>
            {
                if (!string.Equals(ApiKeyInput.Trim(), trimmed, StringComparison.Ordinal))
                {
                    return;
                }
                IsApiKeySaved = false;
                ApiKeyVerification = ApiKeyVerificationState.Invalid(RedactSecret(ex.Message));
            });
        }
    }

    [RelayCommand]
    public void ReplaceApiKey()
    {
        ApiKeyInput = string.Empty;
        _keyStore.DeleteApiKey();
        IsApiKeySaved = false;
        ApiKeyVerification = ApiKeyVerificationState.Unverified;
        FetchedRemoteModels.Clear();
    }

    public string GetSelectedPresetId(OutputMode mode)
    {
        string key = mode.ToStorageKey();
        if (_selectedModePresets.TryGetValue(key, out string? explicitId))
        {
            return explicitId;
        }
        if (mode == OutputMode.PromptStructuring)
        {
            return SelectedPromptPreset.ToStorageKey();
        }
        return ModeStylePreset.PresetsFor(mode).FirstOrDefault()?.Id ?? "default";
    }

    public ModeStylePreset? GetActivePreset(OutputMode mode)
    {
        string id = GetSelectedPresetId(mode);
        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        return presets.FirstOrDefault(p => p.Id == id) ?? presets.FirstOrDefault();
    }

    public void SetPreset(string presetId, OutputMode mode)
    {
        _selectedModePresets[mode.ToStorageKey()] = presetId;
        if (mode == OutputMode.PromptStructuring)
        {
            SelectedPromptPreset = PromptStructurePresetExtensions.FromStorageKey(presetId);
        }
        EditingMode = mode;
        DraftInstructionText = GetInstruction(mode);
        OnPropertyChanged(nameof(ActivePresetTitle));
        OnPropertyChanged(nameof(ActivePresetBadge));
        OnPropertyChanged(nameof(ActivePresetSubtitle));
        OnPropertyChanged(nameof(ActivePresetPreview));
        OnPropertyChanged(nameof(HasActivePresetBadge));
        OnPropertyChanged(nameof(HasActivePresetPreview));
        OnPropertyChanged(nameof(ActiveModePresets));
        SaveSettings();
    }

    public string GetInstruction(OutputMode mode)
    {
        string key = mode.ToStorageKey();
        string activePresetId = GetSelectedPresetId(mode);

        if (activePresetId == "custom_template" &&
            _modeCustomStyles.TryGetValue(key, out string? custom) &&
            !string.IsNullOrWhiteSpace(custom))
        {
            return custom;
        }

        ModeStylePreset? preset = ModeStylePreset.PresetsFor(mode).FirstOrDefault(p => p.Id == activePresetId);
        if (preset != null)
        {
            return preset.SystemInstruction;
        }

        if (_modeCustomStyles.TryGetValue(key, out string? savedCustom) && !string.IsNullOrWhiteSpace(savedCustom))
        {
            return savedCustom;
        }

        return mode.DefaultPrompt();
    }

    [RelayCommand]
    public void SaveDraftInstruction()
    {
        SetInstruction(DraftInstructionText, EditingMode);
        IsPromptEditorExpanded = false;
    }

    public void SetInstruction(string text, OutputMode mode)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }
        string key = mode.ToStorageKey();
        _modeCustomStyles[key] = trimmed;

        string activePresetId = GetSelectedPresetId(mode);
        ModeStylePreset? preset = ModeStylePreset.PresetsFor(mode).FirstOrDefault(p => p.Id == activePresetId);
        if (preset == null || !string.Equals(preset.SystemInstruction.Trim(), trimmed, StringComparison.Ordinal))
        {
            SetPreset("custom_template", mode);
        }
        else
        {
            SaveSettings();
        }
    }

    [RelayCommand]
    public void ResetDraftInstruction() => ResetInstruction(EditingMode);

    public void ResetInstruction(OutputMode mode)
    {
        _modeCustomStyles.Remove(mode.ToStorageKey());
        string defaultId = ModeStylePreset.PresetsFor(mode).FirstOrDefault()?.Id ?? "default";
        SetPreset(defaultId, mode);
        DraftInstructionText = GetInstruction(mode);
    }

    [RelayCommand]
    public void AddDictionaryTerm()
    {
        string candidate = NewDictionaryWord.Trim();
        bool added = AddDictionaryTermValue(candidate);
        if (added)
        {
            NewDictionaryWord = string.Empty;
            DictionaryStatusMessage = $"Added \"{candidate}\" to Personal Dictionary.";
        }
        else if (candidate.Length > 0)
        {
            if (IsBlacklistedTerm(candidate) || candidate.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase))
            {
                NewDictionaryWord = string.Empty;
                DictionaryStatusMessage = "That term is blocked.";
            }
            else
            {
                DictionaryStatusMessage = $"\"{candidate}\" is already in your dictionary.";
            }
        }
    }

    public bool AddDictionaryTermValue(string raw)
    {
        string trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.Length == 0 ||
            IsBlacklistedTerm(trimmed) ||
            trimmed.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase) ||
            DictionaryTerms.Contains(trimmed, StringComparer.Ordinal))
        {
            return false;
        }
        DictionaryTerms.Add(trimmed);
        SaveSettings();
        return true;
    }

    [RelayCommand]
    public void RemoveDictionaryTerm(string term)
    {
        if (DictionaryTerms.Remove(term))
        {
            SaveSettings();
        }
    }

    [RelayCommand]
    public void RefreshDiagnostics()
    {
        string report = _contextBridge.BuildDiagnosticsReport();
        DiagnosticsReport = string.IsNullOrWhiteSpace(report)
            ? $"Hook healthy: {_hotkey.IsHookHealthy}\nMic permission: {_audio.MicPermissionGranted}\nInput device: {_audio.HasInputDevice}"
            : $"{report}\nHook healthy: {_hotkey.IsHookHealthy}\nMic permission: {_audio.MicPermissionGranted}\nInput device: {_audio.HasInputDevice}";
        OnPropertyChanged(nameof(MicPermissionGranted));
        OnPropertyChanged(nameof(HasInputDevice));
        OnPropertyChanged(nameof(IsHookHealthy));
    }

    [RelayCommand]
    public async Task RequestMicrophonePermissionAsync()
    {
        _ = await _audio.RequestMicrophonePermissionAsync().ConfigureAwait(false);
        _uiDispatch(() =>
        {
            OnPropertyChanged(nameof(MicPermissionGranted));
            OnPropertyChanged(nameof(HasInputDevice));
        });
    }

    [RelayCommand]
    public Task ForceRefreshExchangeRateAsync() => RefreshExchangeRateAsync(force: true);

    [RelayCommand]
    public async Task RefreshExchangeRateAsync(bool force = false)
    {
        if (IsFetchingExchangeRate)
        {
            return;
        }
        IsFetchingExchangeRate = true;
        ExchangeRateStatus = "Fetching live FX rates...";
        try
        {
            ExchangeRateState state = await _fx.RefreshIfNeededAsync(force).ConfigureAwait(false);
            _uiDispatch(() =>
            {
                UsdToInrRate = state.UsdToInrRate;
                ExchangeRateStatus = state.SourceLabel;
            });
        }
        finally
        {
            _uiDispatch(() => IsFetchingExchangeRate = false);
        }
    }

    [RelayCommand]
    public void ResetUsage()
    {
        _usageEvents.Clear();
        _store.SaveUsage(_usageEvents);
        RaiseUsageProperties();
    }

    public void RecordUsageEvent(
        double audioDurationSeconds,
        int inputTokens,
        int outputTokens,
        int wordCount = 0,
        bool isPolished = false,
        double estimatedCostUsd = 0,
        bool isEstimated = false)
    {
        UsageEvent evt = new()
        {
            AudioDurationSeconds = audioDurationSeconds,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            WordCount = wordCount,
            IsPolished = isPolished,
            ModelStt = GeminiService.DefaultModelId,
            ModelRewriter = isPolished ? GeminiService.DefaultModelId : null,
            EstimatedCostUsd = estimatedCostUsd,
            IsEstimated = isEstimated
        };
        _usageEvents.Add(evt);
        if (_usageEvents.Count > 1000)
        {
            _usageEvents.RemoveRange(0, _usageEvents.Count - 1000);
        }
        _store.SaveUsage(_usageEvents);
        RaiseUsageProperties();
    }

    public void PrependHistory(DictationRecord record)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan cutoff = HistoryRetention.RetentionInterval();
        _historyRecords.Insert(0, record);
        _historyRecords.RemoveAll(r => (now - r.CreatedAt) > cutoff);
        if (_historyRecords.Count > 200)
        {
            _historyRecords.RemoveRange(200, _historyRecords.Count - 200);
        }
        PersistHistory();
        RebuildFilteredCards();
    }

    public int PurgeExpiredHistory(bool saveIfChanged = true)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan cutoff = HistoryRetention.RetentionInterval();
        int removed = _historyRecords.RemoveAll(r => (now - r.CreatedAt) > cutoff);
        if (removed > 0 && saveIfChanged)
        {
            PersistHistory();
            RebuildFilteredCards();
        }
        return removed;
    }

    public async Task FlushStorageForTestingAsync() => await _store.FlushAsync().ConfigureAwait(false);

    private void LoadHistoryFromStore()
    {
        IReadOnlyList<DictationRecord>? loaded = _store.LoadHistory();
        if (loaded != null)
        {
            _hasSeededStarterHistory = true;
            List<DictationRecord> valid = [];
            foreach (DictationRecord rec in loaded)
            {
                string txt = rec.FormattedText;
                bool isRawJson = txt.Contains("\"original_transcript\":", StringComparison.Ordinal) ||
                                 txt.Contains("\"formatted_text\":", StringComparison.Ordinal);
                bool hasCompetitor = IsBlacklistedTerm(txt) || IsBlacklistedTerm(rec.OriginalTranscript);
                if (!isRawJson && !hasCompetitor && !string.IsNullOrWhiteSpace(txt))
                {
                    valid.Add(rec);
                }
            }
            _historyRecords.Clear();
            _historyRecords.AddRange(valid);
            if (valid.Count != loaded.Count)
            {
                PersistHistory();
            }
            return;
        }

        if (_hasSeededStarterHistory)
        {
            _historyRecords.Clear();
            return;
        }

        _hasSeededStarterHistory = true;
        _historyRecords.Clear();
        _historyRecords.AddRange(CreateDefaultStarterHistory());
        PersistHistory();
    }

    private void LoadUsageFromStore()
    {
        IReadOnlyList<UsageEvent>? loaded = _store.LoadUsage();
        if (loaded != null)
        {
            _usageEvents.Clear();
            _usageEvents.AddRange(loaded);
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        UsageEvent sample1 = new()
        {
            Timestamp = now.AddMinutes(-2),
            AudioDurationSeconds = 82,
            InputTokens = 160,
            OutputTokens = 110,
            WordCount = 205,
            IsPolished = true,
            ModelStt = GeminiService.DefaultModelId,
            ModelRewriter = GeminiService.DefaultModelId,
            EstimatedCostUsd = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 82, inputTokens: 160, outputTokens: 110, isPolished: true),
            IsEstimated = true
        };
        UsageEvent sample2 = new()
        {
            Timestamp = now.AddMinutes(-10),
            AudioDurationSeconds = 126,
            InputTokens = 140,
            OutputTokens = 90,
            WordCount = 315,
            IsPolished = true,
            ModelStt = GeminiService.DefaultModelId,
            ModelRewriter = GeminiService.DefaultModelId,
            EstimatedCostUsd = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 126, inputTokens: 140, outputTokens: 90, isPolished: true),
            IsEstimated = true
        };
        _usageEvents.Clear();
        _usageEvents.Add(sample1);
        _usageEvents.Add(sample2);
        _store.SaveUsage(_usageEvents);
    }

    public static IReadOnlyList<DictationRecord> CreateDefaultStarterHistory()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        DictationRecord item1 = DictationRecord.Create(
            audioDurationSeconds: 18.5,
            mode: OutputMode.PromptStructuring,
            modelId: GeminiService.DefaultModelId,
            targetAppName: "Antigravity",
            targetAppCategory: "AI Assistant",
            originalTranscript: "in svaram ensure that the hands free shortcut quick dictation feature works seamlessly across windows and uses the single model gemini 3.5 flash lite pipeline",
            structuredOutput: """
                Role: Work as a Senior Windows C# / WPF Engineer specializing in UI Automation and low-latency audio pipelines.

                Objective: Ensure Svaram's hands-free shortcut and Quick Dictation pipeline operate reliably across Windows on the single-model Gemini 3.5 Flash-Lite architecture.

                Requirements & Constraints:
                - Verify single-tap shortcut activation, UIA cursor context capture, and direct Ctrl+V paste behavior without skipping rewrite modes.
                - Maintain low-latency speech formatting (`thinkingLevel: minimal`) and phonetic dictionary accuracy.

                Verification: Run `dotnet test Windows/Svaram.slnx` and validate live end-to-end dictation in an external IDE window.
                """,
            latencyMs: 720,
            createdAt: now.AddMinutes(-3));
        item1.ModeHistoryText[OutputMode.Polish.ToStorageKey()] = "In Svaram, ensure that the hands-free shortcut Quick Dictation feature works seamlessly across Windows and uses the single-model Gemini 3.5 Flash-Lite pipeline.";
        item1.ModeHistoryText[OutputMode.Summary.ToStorageKey()] = """
            • Verify Svaram hands-free Quick Dictation shortcut on Windows.
            • Enforce single-model Gemini 3.5 Flash-Lite processing pipeline.
            • Guarantee low-latency direct auto-paste at the cursor.
            """;

        DictationRecord item2 = DictationRecord.Create(
            audioDurationSeconds: 9.2,
            mode: OutputMode.SmartContextual,
            modelId: GeminiService.DefaultModelId,
            targetAppName: "Slack",
            targetAppCategory: "Messaging / Chat",
            originalTranscript: "hey team i just tested svaram on windows with quick dictation and the gemini 3.5 flash lite response is super fast",
            structuredOutput: "Hey team, I just tested Svaram on Windows with Quick Dictation. The Gemini 3.5 Flash-Lite response is super fast!",
            latencyMs: 510,
            createdAt: now.AddMinutes(-15));
        item2.ModeHistoryText[OutputMode.Polish.ToStorageKey()] = "Hey team, I just tested Svaram on Windows with Quick Dictation, and the Gemini 3.5 Flash-Lite response is super fast.";

        DictationRecord item3 = DictationRecord.Create(
            audioDurationSeconds: 22.0,
            mode: OutputMode.Email,
            modelId: GeminiService.DefaultModelId,
            targetAppName: "Outlook",
            targetAppCategory: "Email",
            originalTranscript: "hi team please find the update on svaram we have enabled smart contextual dictation on windows using gemini 3.5 flash lite everything is running smoothly and ready for deployment best regards",
            structuredOutput: """
                Hi Team,

                Please find below the latest update regarding Svaram. We have successfully enabled Smart Contextual dictation across Windows using the Gemini 3.5 Flash-Lite pipeline.

                Everything is operating smoothly and is fully prepared for deployment.

                Best regards,
                """,
            latencyMs: 640,
            createdAt: now.AddHours(-1));
        item3.ModeHistoryText[OutputMode.Summary.ToStorageKey()] = """
            • Svaram update: Smart Contextual dictation successfully enabled on Windows.
            • Powered by the Gemini 3.5 Flash-Lite pipeline with high accuracy.
            • System is validated and ready for production deployment.
            """;

        DictationRecord item4 = DictationRecord.Create(
            audioDurationSeconds: 6.5,
            mode: OutputMode.Transcript,
            modelId: GeminiService.DefaultModelId,
            targetAppName: "Cursor",
            targetAppCategory: "Code / IDE",
            originalTranscript: "dotnet test Windows/Svaram.slnx -c Release",
            structuredOutput: "dotnet test Windows/Svaram.slnx -c Release",
            latencyMs: 380,
            createdAt: now.AddHours(-2));

        DictationRecord item5 = DictationRecord.Create(
            audioDurationSeconds: 14.0,
            mode: OutputMode.Polish,
            modelId: GeminiService.DefaultModelId,
            targetAppName: "Notepad",
            targetAppCategory: "Notes / Docs",
            originalTranscript: "svaram transforms everyday speech into structured prompts using gemini 3.5 flash lite with zero local battery drain on windows",
            structuredOutput: "Svaram transforms everyday speech into structured prompts using Gemini 3.5 Flash-Lite, with zero local battery drain on Windows.",
            latencyMs: 590,
            createdAt: now.AddHours(-4));
        item5.ModeHistoryText[OutputMode.PromptStructuring.ToStorageKey()] = """
            Objective: Explain how Svaram converts everyday speech into intent-adapted prompts on Gemini 3.5 Flash-Lite with zero local battery drain.

            Requirements & Constraints:
            - High-speed single-pass multimodal speech transcription and selective context formatting.
            - Ground prompts safely in active window and UIA cursor context with zero local battery drain.
            """;

        return [item1, item2, item3, item4, item5];
    }

    private void RebuildFilteredCards()
    {
        string q = HistorySearchQuery.Trim();
        IEnumerable<DictationRecord> source = q.Length == 0
            ? _historyRecords
            : _historyRecords.Where(rec =>
                rec.DisplayedText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                rec.OriginalTranscript.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                rec.TargetAppName.Contains(q, StringComparison.OrdinalIgnoreCase));

        HistoryCards.Clear();
        string? lastDay = null;
        foreach (DictationRecord rec in source)
        {
            var card = new DictationCardViewModel(this, rec);
            card.IsTransforming = _cardTransformTokens.ContainsKey(rec.Id) || _activeEnhanceTargetId == rec.Id;
            card.IsEnhancing = _enhancingRecordId == rec.Id;
            card.IsCopied = CopiedRecordId == rec.Id;
            string day = card.DaySectionHeader;
            card.ShowDayHeader = !string.Equals(lastDay, day, StringComparison.Ordinal);
            lastDay = day;
            HistoryCards.Add(card);
        }
        OnPropertyChanged(nameof(HistoryCount));
        OnPropertyChanged(nameof(HasNoHistory));
        OnPropertyChanged(nameof(LatestHistoryCard));
        OnPropertyChanged(nameof(HasLatestHistory));
        OnPropertyChanged(nameof(ClearAllHistoryButtonLabel));
    }

    private void UpdateCardInView(DictationRecord updated)
    {
        DictationCardViewModel? card = HistoryCards.FirstOrDefault(c => c.Id == updated.Id);
        card?.UpdateRecord(updated);
    }

    private void SetCardTransforming(Guid recordId, bool value)
    {
        DictationCardViewModel? card = HistoryCards.FirstOrDefault(c => c.Id == recordId);
        if (card != null) card.IsTransforming = value;
    }

    private void SetCardEnhancing(Guid recordId, bool value)
    {
        DictationCardViewModel? card = HistoryCards.FirstOrDefault(c => c.Id == recordId);
        if (card != null) card.IsEnhancing = value;
    }

    private void ClearEnhanceTransformState(Guid? targetId)
    {
        if (targetId.HasValue)
        {
            SetCardEnhancing(targetId.Value, false);
            SetCardTransforming(targetId.Value, false);
        }
        if (_activeEnhanceTargetId == targetId)
        {
            _activeEnhanceTargetId = null;
        }
    }

    private void CancelCardTransform(Guid recordId)
    {
        if (_cardTransformCts.TryGetValue(recordId, out CancellationTokenSource? cts))
        {
            cts.Cancel();
            _cardTransformCts.Remove(recordId);
        }
        _cardTransformTokens.Remove(recordId);
        SetCardTransforming(recordId, false);
    }

    private void CopyText(string text, Guid recordId)
    {
        _clipboard.SetText(text);
        Guid? prev = CopiedRecordId;
        CopiedRecordId = recordId;
        if (prev.HasValue)
        {
            DictationCardViewModel? prevCard = HistoryCards.FirstOrDefault(c => c.Id == prev.Value);
            if (prevCard != null) prevCard.IsCopied = false;
        }
        DictationCardViewModel? curCard = HistoryCards.FirstOrDefault(c => c.Id == recordId);
        if (curCard != null) curCard.IsCopied = true;

        _copiedResetCts?.Cancel();
        CancellationTokenSource cts = new();
        _copiedResetCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1500, cts.Token).ConfigureAwait(false);
                _uiDispatch(() =>
                {
                    if (!cts.IsCancellationRequested && CopiedRecordId == recordId)
                    {
                        CopiedRecordId = null;
                        DictationCardViewModel? card = HistoryCards.FirstOrDefault(c => c.Id == recordId);
                        if (card != null) card.IsCopied = false;
                    }
                });
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private static UsageSummary SummarizeUsage(IEnumerable<UsageEvent> events)
    {
        double totalSecs = 0;
        int totalTokens = 0;
        int totalWords = 0;
        double totalCost = 0;
        int polished = 0;
        int direct = 0;
        bool estimated = false;

        foreach (UsageEvent e in events)
        {
            totalSecs += e.AudioDurationSeconds;
            int audioTokens = GeminiPricingEstimator.EstimateAudioTokens(e.AudioDurationSeconds);
            totalTokens += audioTokens + e.InputTokens + e.OutputTokens;
            totalWords += e.WordCount;
            totalCost += e.EstimatedCostUsd;
            if (e.IsPolished) polished++; else direct++;
            if (e.IsEstimated) estimated = true;
        }

        return new UsageSummary
        {
            AudioDurationSeconds = totalSecs,
            TotalTokens = totalTokens,
            TotalWords = totalWords,
            EstimatedCostUsd = totalCost,
            SessionCount = polished + direct,
            PolishedCount = polished,
            DirectCount = direct,
            ContainsEstimatedEntries = estimated
        };
    }

    private void RaiseUsageProperties()
    {
        OnPropertyChanged(nameof(TodayUsage));
        OnPropertyChanged(nameof(Rolling24HourUsage));
        OnPropertyChanged(nameof(TotalUsage));
        OnPropertyChanged(nameof(TodayCostFormatted));
        OnPropertyChanged(nameof(Rolling24HourCostFormatted));
        OnPropertyChanged(nameof(TotalCostFormatted));
        OnPropertyChanged(nameof(SidebarWordsFormatted));
        OnPropertyChanged(nameof(SidebarWpmFormatted));
    }

    private void SaveSettings()
    {
        AppSettings snapshot = new()
        {
            SelectedOutputModeKey = SelectedOutputMode.ToStorageKey(),
            PromptPresetKey = SelectedPromptPreset.ToStorageKey(),
            SelectedHotkeyKey = SelectedHotkey.ToStorageKey(),
            HistoryRetentionKey = HistoryRetention.ToStorageKey(),
            UsageCurrencyKey = SelectedCurrency.ToStorageKey(),
            AutoPasteEnabled = AutoPasteEnabled,
            RestoreClipboardAfterPaste = RestoreClipboardAfterPaste,
            PlaySoundEffects = PlaySoundEffects,
            ShowFloatingPill = ShowFloatingPill,
            ContextAwarenessEnabled = ContextAwarenessEnabled,
            IncludeCursorContext = IncludeCursorContext,
            EnableDynamicPersona = EnableDynamicPersona,
            SkipPolishing = SkipPolishing,
            LaunchAtLogin = LaunchAtStartup,
            SidebarShowsUsage = SidebarShowsUsage,
            HasSeededStarterHistory = _hasSeededStarterHistory,
            CustomDictionaryWords = DictionaryTerms.ToList(),
            ModeCustomStyles = new Dictionary<string, string>(_modeCustomStyles, StringComparer.Ordinal),
            SelectedModePresets = new Dictionary<string, string>(_selectedModePresets, StringComparer.Ordinal)
        };
        _store.SaveSettings(snapshot);
    }

    private void PersistHistory() => _store.SaveHistory(_historyRecords);

    private void StartConnectionPrewarmLoop(string apiKey)
    {
        StopConnectionPrewarm();
        CancellationTokenSource cts = new();
        _prewarmCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await _gemini.PrewarmConnectionAsync(apiKey, cts.Token).ConfigureAwait(false);
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(20), cts.Token).ConfigureAwait(false);
                    if (!_audio.IsRecording)
                    {
                        break;
                    }
                    await _gemini.PrewarmConnectionAsync(apiKey, cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private void StopConnectionPrewarm()
    {
        _prewarmCts?.Cancel();
        _prewarmCts = null;
    }

    private void SchedulePillReset(double seconds)
    {
        CancelResetTimer();
        CancellationTokenSource cts = new();
        _statusResetCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(0.05, seconds)), cts.Token).ConfigureAwait(false);
                _uiDispatch(() =>
                {
                    if (!cts.IsCancellationRequested && !_audio.IsRecording && _processingCts == null)
                    {
                        PillState = PillIndicatorState.Resting;
                        ActiveContext = ActiveAppContext.Empty;
                    }
                });
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private void CancelResetTimer()
    {
        _statusResetCts?.Cancel();
        _statusResetCts = null;
    }

    private void StartRetentionSweepTimer()
    {
        _retentionLoopCts?.Cancel();
        CancellationTokenSource cts = new();
        _retentionLoopCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(60), cts.Token).ConfigureAwait(false);
                    _uiDispatch(() => PurgeExpiredHistory(saveIfChanged: true));
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private string RedactSecret(string message)
        => GeminiService.RedactSecrets(message, ApiKeyInput);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _statusResetCts?.Cancel();
        _copiedResetCts?.Cancel();
        _processingCts?.Cancel();
        _prewarmCts?.Cancel();
        _retentionLoopCts?.Cancel();
        _micPermCts?.Cancel();
        foreach (CancellationTokenSource cts in _cardTransformCts.Values)
        {
            cts.Cancel();
        }
        _cardTransformCts.Clear();
    }
}
