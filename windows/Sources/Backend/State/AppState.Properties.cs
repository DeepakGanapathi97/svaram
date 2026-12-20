using System.Collections.ObjectModel;
using Svaram.Models;
using Svaram.Stores;

namespace Svaram.State;

public sealed partial class AppState
{
    private string _selectedModelId = GeminiModelInfo.TranscriptionModelId;
    private OutputMode _selectedMode = OutputMode.SmartContextual;
    private PromptStructurePreset _promptStructurePreset = PromptStructurePreset.StandardSpec;
    private HotkeyOption _selectedHotkey = HotkeyOptionExtensions.Default;
    private CustomHotkeyBinding? _customHotkey;
    private bool _isRecordingShortcut;
    private IReadOnlyList<string> _shortcutRecordingLiveKeys = [];
    private string? _shortcutRecordingError;
    private bool _shortcutSavedFeedback;
    private CancellationTokenSource? _shortcutSavedResetCts;
    private bool _autoPasteIntoActiveApp = true;
    private bool _restoreClipboardAfterPaste;
    private bool _showFloatingPill = true;
    private bool _showDailyStatistics = true;
    private AppearancePreference _appearance = AppearancePreference.System;
    private HistoryRetentionOption _historyRetention = HistoryRetentionOption.SevenDays;
    private IReadOnlyDictionary<string, string> _customPrompts = new Dictionary<string, string>(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string> _selectedModePresets = new Dictionary<string, string>(StringComparer.Ordinal);
    private IReadOnlyList<string> _dictionaryTerms = [];
    private IReadOnlyList<DictationRecord> _history = [];

    private HubTab _selectedTab = HubTab.Transcripts;
    private string _historySearchQuery = string.Empty;
    private PillIndicatorState _pillState = PillIndicatorState.Resting;
    private ActiveAppContext _activeContext = EmptyWindowsContext;
    private string _lastOutputText = string.Empty;
    private string _studioDraft = string.Empty;
    private (int Location, int Length)? _studioSelection;
    private DictationTarget _activeDictationTarget = DictationTarget.External;
    private OutputMode _editingMode = OutputMode.StructuredPrompt;
    private string _draftInstructionText = string.Empty;
    private bool _isStylePresetsExpanded;
    private bool _isPromptEditorExpanded;
    private bool _isLoadingStudioDraft;
    private bool _canRetryLastDictation;
    private Guid? _transformingRecordId;
    private IReadOnlySet<Guid> _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>());
    private Guid? _pendingDeleteRecordId;
    private Guid? _copiedRecordId;
    private Guid? _selectedTranscriptRecordId;
    private string _quickComposeText = string.Empty;
    private bool _isQuickTransforming;
    private bool _studioDraftCopied;

    /// <summary>Occurs when <see cref="ShouldShowFloatingPill"/> changes.</summary>
    public event Action<bool>? FloatingPillVisibilityChanged;

    /// <summary>Occurs when <see cref="SelectedModelId"/> changes.</summary>
    public event Action<string>? ModelChanged;

    /// <summary>Occurs when <see cref="SelectedMode"/> changes.</summary>
    public event Action<OutputMode>? ModeChanged;

    /// <summary>Occurs when <see cref="Appearance"/> changes.</summary>
    public event Action<AppearancePreference>? AppearanceChanged;

    /// <summary>Gets or sets the selected model identifier.</summary>
    public string SelectedModelId
    {
        get => _selectedModelId;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? GeminiModelInfo.TranscriptionModelId : value;
            if (SetProperty(ref _selectedModelId, normalized))
            {
                _settingsStore.SetSelectedModelId(normalized);
                ModelChanged?.Invoke(normalized);
                OnPropertyChanged(nameof(EffectiveModelId));
                OnPropertyChanged(nameof(SelectableGeminiModels));
                OnPropertyChanged(nameof(ActiveRecordModelLabel));
            }
        }
    }

    /// <summary>Gets the active Gemini transcription model identifier.</summary>
    public string EffectiveModelId =>
        GeminiModelInfo.SupportsAudioTranscription(_selectedModelId)
            ? _selectedModelId
            : GeminiModelInfo.TranscriptionModelId;

    /// <summary>Gets or sets the active output mode.</summary>
    public OutputMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (SetProperty(ref _selectedMode, value))
            {
                _settingsStore.SetSelectedMode(value);
                if (value is OutputMode.Direct or OutputMode.SmartContextual)
                {
                    IsStylePresetsExpanded = false;
                    IsPromptEditorExpanded = false;
                }

                EditingMode = value;
                DraftInstructionText = Instruction(value);
                ModeChanged?.Invoke(value);
                OnPropertyChanged(nameof(NeedsGeminiKeyForFormatting));
            }
        }
    }

    /// <summary>Gets or sets the active structured prompt preset.</summary>
    public PromptStructurePreset PromptStructurePreset
    {
        get => _promptStructurePreset;
        set
        {
            if (SetProperty(ref _promptStructurePreset, value))
            {
                _settingsStore.SetPromptStructurePreset(value);
                if (value != PromptStructurePreset.CustomTemplate)
                {
                    DraftInstructionText = Instruction(EditingMode);
                }
            }
        }
    }

    /// <summary>Gets or sets the preset global hotkey option (assigning clears any custom recorded override).</summary>
    public HotkeyOption SelectedHotkey
    {
        get => _selectedHotkey;
        set
        {
            bool changed = SetProperty(ref _selectedHotkey, value);
            if (changed)
            {
                _settingsStore.SetSelectedHotkey(value);
                _hotkeySource.SelectedHotkey = value;
            }

            if (_customHotkey is not null)
            {
                CustomHotkey = null;
            }
            else if (changed)
            {
                NotifyActiveHotkeyProperties();
            }
        }
    }

    /// <summary>Gets or sets the user-recorded custom hotkey binding, or <c>null</c> to use <see cref="SelectedHotkey"/>.</summary>
    public CustomHotkeyBinding? CustomHotkey
    {
        get => _customHotkey;
        set
        {
            if (SetProperty(ref _customHotkey, value))
            {
                _settingsStore.SetCustomHotkey(value);
                _hotkeySource.CustomHotkey = value;
                NotifyActiveHotkeyProperties();
            }
        }
    }

    /// <summary>Gets whether a custom keyboard shortcut is currently overriding built-in presets.</summary>
    public bool IsUsingCustomHotkey => _customHotkey is not null;

    /// <summary>Gets the full readable label for the active preset or custom dictation shortcut.</summary>
    public string ActiveHotkeyDisplayName => _customHotkey?.DisplayName ?? _selectedHotkey.GetDisplayName();

    /// <summary>Gets the compact badge text for the active preset or custom dictation shortcut.</summary>
    public string ActiveHotkeyPillBadge => _customHotkey?.PillBadge ?? _selectedHotkey.GetPillBadge();

    /// <summary>Gets the ordered keycap labels for the active preset or custom dictation shortcut.</summary>
    public IReadOnlyList<string> ActiveHotkeyKeyCapLabels =>
        _customHotkey?.KeyCapLabels
        ?? _selectedHotkey switch
        {
            HotkeyOption.CtrlWin => ["Ctrl", "Win"],
            HotkeyOption.RightAlt => ["Alt R"],
            HotkeyOption.RightCtrl => ["Ctrl R"],
            _ => ["Ctrl", "Win"],
        };

    /// <summary>Gets whether the shortcut recorder UI is currently listening for a key or key chord.</summary>
    public bool IsRecordingShortcut
    {
        get => _isRecordingShortcut;
        private set => SetProperty(ref _isRecordingShortcut, value);
    }

    /// <summary>Gets the live held keycap labels displayed while recording a shortcut.</summary>
    public IReadOnlyList<string> ShortcutRecordingLiveKeys
    {
        get => _shortcutRecordingLiveKeys;
        private set => SetProperty(ref _shortcutRecordingLiveKeys, value);
    }

    /// <summary>Gets the validation error message from the most recent rejected custom shortcut attempt.</summary>
    public string? ShortcutRecordingError
    {
        get => _shortcutRecordingError;
        private set => SetProperty(ref _shortcutRecordingError, value);
    }

    /// <summary>Gets whether the UI should briefly show confirmation that a shortcut was saved.</summary>
    public bool ShortcutSavedFeedback
    {
        get => _shortcutSavedFeedback;
        private set => SetProperty(ref _shortcutSavedFeedback, value);
    }

    private void NotifyActiveHotkeyProperties()
    {
        OnPropertyChanged(nameof(IsUsingCustomHotkey));
        OnPropertyChanged(nameof(ActiveHotkeyDisplayName));
        OnPropertyChanged(nameof(ActiveHotkeyPillBadge));
        OnPropertyChanged(nameof(ActiveHotkeyKeyCapLabels));
    }

    /// <summary>Gets or sets whether finished dictations paste automatically into the target app.</summary>
    public bool AutoPasteIntoActiveApp
    {
        get => _autoPasteIntoActiveApp;
        set
        {
            if (SetProperty(ref _autoPasteIntoActiveApp, value))
            {
                _settingsStore.SetAutoPaste(value);
            }
        }
    }

    /// <summary>Gets or sets whether the previous clipboard contents restore after pasting.</summary>
    public bool RestoreClipboardAfterPaste
    {
        get => _restoreClipboardAfterPaste;
        set
        {
            if (SetProperty(ref _restoreClipboardAfterPaste, value))
            {
                _settingsStore.SetRestoreClipboard(value);
            }
        }
    }

    /// <summary>Gets or sets whether the floating pill is enabled for external dictations.</summary>
    public bool ShowFloatingPill
    {
        get => _showFloatingPill;
        set
        {
            if (SetProperty(ref _showFloatingPill, value))
            {
                _settingsStore.SetShowFloatingPill(value);
                OnPropertyChanged(nameof(ShouldShowFloatingPill));
                FloatingPillVisibilityChanged?.Invoke(ShouldShowFloatingPill);
            }
        }
    }

    /// <summary>Gets or sets whether daily usage statistics appear in the hub header.</summary>
    public bool ShowDailyStatistics
    {
        get => _showDailyStatistics;
        set
        {
            if (SetProperty(ref _showDailyStatistics, value))
            {
                _settingsStore.SetShowDailyStatistics(value);
            }
        }
    }

    /// <summary>Gets or sets the hub appearance preference.</summary>
    public AppearancePreference Appearance
    {
        get => _appearance;
        set
        {
            if (SetProperty(ref _appearance, value))
            {
                _settingsStore.SetAppearance(value);
                AppearanceChanged?.Invoke(value);
            }
        }
    }

    /// <summary>Gets or sets the history retention window.</summary>
    public HistoryRetentionOption HistoryRetention
    {
        get => _historyRetention;
        set
        {
            if (SetProperty(ref _historyRetention, value))
            {
                _settingsStore.SetHistoryRetention(value);
                PurgeExpiredHistory();
            }
        }
    }

    /// <summary>Gets or sets custom mode instructions keyed by output mode raw value.</summary>
    public IReadOnlyDictionary<string, string> CustomPrompts
    {
        get => _customPrompts;
        set
        {
            IReadOnlyDictionary<string, string> normalized = value ?? new Dictionary<string, string>(StringComparer.Ordinal);
            if (SetProperty(ref _customPrompts, normalized))
            {
                _settingsStore.SetCustomPrompts(normalized);
            }
        }
    }

    /// <summary>Gets or sets selected preset identifiers keyed by output mode raw value.</summary>
    public IReadOnlyDictionary<string, string> SelectedModePresets
    {
        get => _selectedModePresets;
        set
        {
            IReadOnlyDictionary<string, string> normalized = value ?? new Dictionary<string, string>(StringComparer.Ordinal);
            if (SetProperty(ref _selectedModePresets, normalized))
            {
                _settingsStore.SetSelectedModePresets(normalized);
            }
        }
    }

    /// <summary>Gets or sets the personal dictionary terms.</summary>
    public IReadOnlyList<string> DictionaryTerms
    {
        get => _dictionaryTerms;
        set
        {
            IReadOnlyList<string> normalized = value ?? [];
            if (SetProperty(ref _dictionaryTerms, normalized))
            {
                _settingsStore.SetDictionaryTerms(normalized);
            }
        }
    }

    /// <summary>Gets the persisted dictation history ordered newest first.</summary>
    public IReadOnlyList<DictationRecord> History
    {
        get => _history;
        private set
        {
            if (SetProperty(ref _history, value))
            {
                OnPropertyChanged(nameof(FilteredHistory));
            }
        }
    }

    /// <summary>Gets or sets the transcript search query.</summary>
    public string HistorySearchQuery
    {
        get => _historySearchQuery;
        set
        {
            if (SetProperty(ref _historySearchQuery, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(FilteredHistory));
            }
        }
    }

    /// <summary>Gets history records matching <see cref="HistorySearchQuery"/>.</summary>
    public IReadOnlyList<DictationRecord> FilteredHistory => HistoryStore.Filter(History, HistorySearchQuery);

    /// <summary>Gets or sets the selected navigation tab in the hub window.</summary>
    public HubTab SelectedTab
    {
        get => _selectedTab;
        set => SetProperty(ref _selectedTab, value);
    }

    /// <summary>Gets or sets the current floating pill state.</summary>
    public PillIndicatorState PillState
    {
        get => _pillState;
        set
        {
            if (SetProperty(ref _pillState, value))
            {
                if (value.IsResting && _activeDictationTarget != DictationTarget.External)
                {
                    _activeDictationTarget = DictationTarget.External;
                    OnPropertyChanged(nameof(ActiveDictationTarget));
                }

                OnPropertyChanged(nameof(ShouldShowFloatingPill));
                FloatingPillVisibilityChanged?.Invoke(ShouldShowFloatingPill);
            }
        }
    }

    /// <summary>Gets or sets the active target application context for the current session.</summary>
    public ActiveAppContext ActiveContext
    {
        get => _activeContext;
        set => SetProperty(ref _activeContext, value ?? EmptyWindowsContext);
    }

    /// <summary>Gets the most recently produced formatted output text.</summary>
    public string LastOutputText
    {
        get => _lastOutputText;
        private set => SetProperty(ref _lastOutputText, value);
    }

    /// <summary>Gets whether a failed dictation is held in memory for one-tap retry.</summary>
    public bool CanRetryLastDictation
    {
        get => _canRetryLastDictation;
        private set
        {
            if (SetProperty(ref _canRetryLastDictation, value))
            {
                RetryLastFailedDictationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets whether any dictation is currently encoding, formatting, or delivering.</summary>
    public bool IsProcessingDictation
    {
        get
        {
            using (_processingLock.EnterScope())
            {
                return _inFlightProcessingRunIds.Count > 0;
            }
        }
    }

    /// <summary>Gets or sets Studio's persistent draft text.</summary>
    public string StudioDraft
    {
        get => _studioDraft;
        set
        {
            if (SetProperty(ref _studioDraft, value ?? string.Empty))
            {
                ClearStudioDraftCommand.NotifyCanExecuteChanged();
                CopyStudioDraftCommand.NotifyCanExecuteChanged();
                FormatStudioDraftCommand.NotifyCanExecuteChanged();
                if (!_isLoadingStudioDraft)
                {
                    ScheduleStudioDraftSave();
                }
            }
        }
    }

    /// <summary>Gets or sets Studio's current editor selection range in UTF-16 offsets.</summary>
    public (int Location, int Length)? StudioSelection
    {
        get => _studioSelection;
        set => SetProperty(ref _studioSelection, value);
    }

    /// <summary>Gets or sets where the current dictation result is delivered.</summary>
    public DictationTarget ActiveDictationTarget
    {
        get => _activeDictationTarget;
        set
        {
            if (SetProperty(ref _activeDictationTarget, value))
            {
                OnPropertyChanged(nameof(ShouldShowFloatingPill));
                FloatingPillVisibilityChanged?.Invoke(ShouldShowFloatingPill);
            }
        }
    }

    /// <summary>Gets whether the floating pill window should currently be visible.</summary>
    // macOS: AppState.shouldShowFloatingPill
    public bool ShouldShowFloatingPill =>
        ShowFloatingPill && !PillState.IsResting && ActiveDictationTarget != DictationTarget.Studio;

    /// <summary>Gets or sets the stop tail padding in seconds used for this instance.</summary>
    public double StopTailPaddingSeconds { get; set; }

    /// <summary>Gets whether microphone capture is currently active.</summary>
    public bool IsRecording => _audioCapture.IsRecording;

    /// <summary>Gets elapsed seconds for the active microphone capture session.</summary>
    public double RecordingDurationSeconds => _audioCapture.RecordingDurationSeconds;

    /// <summary>Gets the rolling live waveform meter levels from audio capture.</summary>
    public IReadOnlyList<double> WaveformLevels => _audioCapture.WaveformLevels;

    /// <summary>Gets or sets the mode currently shown in the prompt editor.</summary>
    public OutputMode EditingMode
    {
        get => _editingMode;
        set => SetProperty(ref _editingMode, value);
    }

    /// <summary>Gets or sets the draft instruction text displayed in the prompt editor.</summary>
    public string DraftInstructionText
    {
        get => _draftInstructionText;
        set => SetProperty(ref _draftInstructionText, value ?? string.Empty);
    }

    /// <summary>Gets or sets whether style presets are expanded in Preferences.</summary>
    public bool IsStylePresetsExpanded
    {
        get => _isStylePresetsExpanded;
        set => SetProperty(ref _isStylePresetsExpanded, value);
    }

    /// <summary>Gets or sets whether the custom prompt editor is expanded in Preferences.</summary>
    public bool IsPromptEditorExpanded
    {
        get => _isPromptEditorExpanded;
        set => SetProperty(ref _isPromptEditorExpanded, value);
    }

    /// <summary>Resolves the effective system instruction for <paramref name="mode"/>.</summary>
    public string Instruction(OutputMode mode) =>
        SettingsResolver.ResolvedInstruction(mode, SelectedModePresets, PromptStructurePreset, CustomPrompts);

    /// <summary>Gets the identifier of the most recently started transforming or enhancing record.</summary>
    public Guid? TransformingRecordId
    {
        get
        {
            using (_transformLock.EnterScope())
            {
                return _transformingRecordId;
            }
        }
    }

    /// <summary>Gets the set of history record identifiers currently rewriting or enhancing.</summary>
    public IReadOnlySet<Guid> TransformingRecordIds
    {
        get
        {
            using (_transformLock.EnterScope())
            {
                return _transformingRecordIdsSnapshot;
            }
        }
    }

    /// <summary>Gets the history record identifier currently recording a voice Enhance follow-up.</summary>
    public Guid? EnhancingRecordId
    {
        get => _enhancingRecordId;
        private set => SetProperty(ref _enhancingRecordId, value);
    }

    /// <summary>Gets or sets the history record identifier awaiting delete confirmation in the UI.</summary>
    public Guid? PendingDeleteRecordId
    {
        get => _pendingDeleteRecordId;
        set => SetProperty(ref _pendingDeleteRecordId, value);
    }

    /// <summary>Gets the history record identifier whose text was recently copied.</summary>
    public Guid? CopiedRecordId
    {
        get
        {
            using (_transformLock.EnterScope())
            {
                return _copiedRecordId;
            }
        }
    }

    /// <summary>Gets or sets the currently selected record identifier in the Transcripts tab.</summary>
    public Guid? SelectedTranscriptRecordId
    {
        get => _selectedTranscriptRecordId;
        set => SetProperty(ref _selectedTranscriptRecordId, value);
    }

    /// <summary>Gets or sets the text entered into Studio's Quick Compose field.</summary>
    public string QuickComposeText
    {
        get => _quickComposeText;
        set
        {
            if (SetProperty(ref _quickComposeText, value ?? string.Empty))
            {
                CreateCardFromQuickTextCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets whether a Studio Format or Quick Compose request is currently running.</summary>
    public bool IsQuickTransforming
    {
        get
        {
            using (_transformLock.EnterScope())
            {
                return _isQuickTransforming;
            }
        }
    }

    /// <summary>Gets whether the Studio draft was recently copied to the clipboard.</summary>
    public bool StudioDraftCopied
    {
        get
        {
            using (_transformLock.EnterScope())
            {
                return _studioDraftCopied;
            }
        }
    }
}
