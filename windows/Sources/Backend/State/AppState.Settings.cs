using System.Collections.ObjectModel;
using Svaram.AI;
using Svaram.Models;
using Svaram.Stores;

namespace Svaram.State;

public sealed partial class AppState
{
    /// <summary>Consumer title for the cloud processing card in Preferences.</summary>
    // macOS: AppState.cloudServiceTitle
    public const string CloudServiceTitle = "Svaram Cloud";

    /// <summary>Consumer subtitle explaining cloud voice processing readiness.</summary>
    // macOS: AppState.cloudServiceSubtitle
    public const string CloudServiceSubtitle = "Ready out of the box with secure, low-latency voice processing.";

    /// <summary>Status label displayed when Svaram Cloud is configured.</summary>
    // macOS: AppState.cloudServiceStatusLabel
    public const string CloudServiceStatusLabel = "Connected and ready";

    /// <summary>Button label for running a manual cloud connectivity check in Preferences.</summary>
    // macOS: AppState.cloudConnectionButtonTitle
    public const string CloudConnectionButtonTitle = "Check";

    /// <summary>Status text shown while a cloud connectivity check is running.</summary>
    // macOS: CloudServiceCardView "Checking service connection"
    public const string CloudConnectionCheckingMessage = "Checking service connection";

    /// <summary>Confirmation message shown when the cloud connectivity check succeeds.</summary>
    // macOS: AppState.cloudConnectionReadyMessage
    public const string CloudConnectionReadyMessage = "All good. Connected and ready to dictate.";

    /// <summary>UI-bound timeout applied to Preferences cloud connectivity checks.</summary>
    // Windows: Preferences "Check" uses a 10s UI-bound timeout instead of the 90s compose default.
    public static readonly TimeSpan CloudCheckTimeout = ComposeClient.DefaultConnectivityCheckTimeout;

    private const string CustomTemplatePresetId = "custom_template"; // macOS: AppState+UsageAndSettings.setInstruction

    private readonly Lock _cloudCheckLock = new();
    private CancellationTokenSource? _cloudCheckCts;
    private Guid? _cloudCheckRunToken;

    private CloudConnectionState _cloudConnectionState = CloudConnectionState.Idle;
    private IReadOnlyList<string> _fetchedRemoteModels = [];
    private string _newDictionaryWord = string.Empty;
    private bool _isPillHovering;
    private bool _isModelListExpanded;
    private bool _isShortcutSettingsExpanded;
    private int _scrollToShortcutSettingsTrigger;
    private int _scrollToUsageSettingsTrigger;

    /// <summary>Gets the built-in default vocabulary terms seeded on fresh installs.</summary>
    // macOS: AppState.defaultDictionaryTerms
    public static IReadOnlyList<string> DefaultDictionaryTerms => DictionaryStore.DefaultTerms;

    /// <summary>Gets the current Svaram Cloud connectivity check state.</summary>
    public CloudConnectionState CloudConnectionState
    {
        get => _cloudConnectionState;
        private set => SetProperty(ref _cloudConnectionState, value);
    }

    /// <summary>Gets the sorted remote model identifiers returned by the last cloud check.</summary>
    public IReadOnlyList<string> FetchedRemoteModels
    {
        get => _fetchedRemoteModels;
        private set => SetProperty(ref _fetchedRemoteModels, value);
    }

    /// <summary>Gets or sets the draft term text entered in the Vocabulary add input.</summary>
    public string NewDictionaryWord
    {
        get => _newDictionaryWord;
        set => SetProperty(ref _newDictionaryWord, value ?? string.Empty);
    }

    /// <summary>Gets or sets whether the pointer is currently hovering over the floating pill.</summary>
    public bool IsPillHovering
    {
        get => _isPillHovering;
        set => SetProperty(ref _isPillHovering, value);
    }

    /// <summary>Gets or sets whether the Preferences model details panel is expanded.</summary>
    public bool IsModelListExpanded
    {
        get => _isModelListExpanded;
        set => SetProperty(ref _isModelListExpanded, value);
    }

    /// <summary>Gets or sets whether shortcut details are expanded in Preferences.</summary>
    public bool IsShortcutSettingsExpanded
    {
        get => _isShortcutSettingsExpanded;
        set => SetProperty(ref _isShortcutSettingsExpanded, value);
    }

    /// <summary>Gets the monotonically incrementing trigger to scroll Preferences to the shortcut card.</summary>
    public int ScrollToShortcutSettingsTrigger
    {
        get => _scrollToShortcutSettingsTrigger;
        private set => SetProperty(ref _scrollToShortcutSettingsTrigger, value);
    }

    /// <summary>Gets the monotonically incrementing trigger to scroll Preferences to the usage card.</summary>
    public int ScrollToUsageSettingsTrigger
    {
        get => _scrollToUsageSettingsTrigger;
        private set => SetProperty(ref _scrollToUsageSettingsTrigger, value);
    }

    /// <summary>Returns whether <paramref name="text"/> contains a banned term case-insensitively.</summary>
    // macOS: AppState.isBlacklistedTerm
    public static bool IsBlacklistedTerm(string? text) =>
        DictionaryStore.IsBlacklistedTerm(text);

    /// <summary>Sets the active model identifier, normalizing to the built-in transcription model.</summary>
    // macOS: AppState.selectModel
    public void SelectModel(string? modelId = null)
    {
        _ = modelId;
        if (_disposed)
        {
            return;
        }

        SelectedModelId = GeminiModelInfo.TranscriptionModelId;
    }

    /// <summary>Returns the active style preset identifier for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.selectedPresetId
    public string SelectedPresetId(OutputMode mode) =>
        SettingsResolver.SelectedPresetId(mode, SelectedModePresets, PromptStructurePreset);

    /// <summary>Returns the resolved style preset metadata for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.activePreset
    public ModeStylePreset ActivePreset(OutputMode mode) =>
        SettingsResolver.ActivePreset(mode, SelectedModePresets, PromptStructurePreset);

    /// <summary>Formats a non-redundant mode and preset display title for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.combinedModePresetTitle
    public string CombinedModePresetTitle(OutputMode mode, bool concise = false) =>
        ModeStylePreset.CombinedDisplayTitle(
            modeLabel: concise ? mode.GetShortLabel() : mode.GetTitle(),
            modeFullTitle: mode.GetTitle(),
            presetTitle: ActivePreset(mode).Title);

    /// <summary>Selects a preset for <paramref name="mode"/> and syncs the prompt editor draft.</summary>
    // macOS: AppState+UsageAndSettings.setPreset
    public void SetPreset(string presetId, OutputMode mode)
    {
        if (_disposed || string.IsNullOrWhiteSpace(presetId))
        {
            return;
        }

        Dictionary<string, string> updated = new(SelectedModePresets, StringComparer.Ordinal)
        {
            [mode.ToRawValue()] = presetId,
        };
        SelectedModePresets = new ReadOnlyDictionary<string, string>(updated);

        if (mode == OutputMode.StructuredPrompt
            && PromptStructurePresetExtensions.TryParseRawValue(presetId, out PromptStructurePreset structurePreset))
        {
            PromptStructurePreset = structurePreset;
        }

        EditingMode = mode;
        DraftInstructionText = Instruction(mode);
    }

    /// <summary>Saves a custom system instruction for <paramref name="mode"/> and marks it as custom when altered.</summary>
    // macOS: AppState+UsageAndSettings.setInstruction
    public void SetInstruction(string? text, OutputMode mode)
    {
        if (_disposed)
        {
            return;
        }

        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        Dictionary<string, string> updated = new(CustomPrompts, StringComparer.Ordinal)
        {
            [mode.ToRawValue()] = trimmed,
        };
        CustomPrompts = new ReadOnlyDictionary<string, string>(updated);

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        string activePresetId = SelectedPresetId(mode);
        string? activeSystemInstruction = null;
        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].Id, activePresetId, StringComparison.Ordinal))
            {
                activeSystemInstruction = presets[i].SystemInstruction;
                break;
            }
        }

        if (!string.Equals(activeSystemInstruction, trimmed, StringComparison.Ordinal))
        {
            SetPreset(CustomTemplatePresetId, mode);
        }
    }

    /// <summary>Clears any custom instruction for <paramref name="mode"/> and restores its default preset.</summary>
    // macOS: AppState+UsageAndSettings.resetInstruction
    public void ResetInstruction(OutputMode mode)
    {
        if (_disposed)
        {
            return;
        }

        string key = mode.ToRawValue();
        if (CustomPrompts.ContainsKey(key))
        {
            Dictionary<string, string> updated = new(CustomPrompts, StringComparer.Ordinal);
            updated.Remove(key);
            CustomPrompts = new ReadOnlyDictionary<string, string>(updated);
        }

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        string defaultPresetId = presets.Count > 0 ? presets[0].Id : "default";
        SetPreset(defaultPresetId, mode);
        DraftInstructionText = Instruction(mode);
    }

    /// <summary>Validates and appends a vocabulary term to the personal dictionary.</summary>
    // macOS: AppState+UsageAndSettings.addDictionaryTerm
    public bool AddDictionaryTerm(string? raw)
    {
        if (_disposed)
        {
            return false;
        }

        string? sanitized = DictionaryStore.CanInsert(raw, DictionaryTerms);
        if (sanitized is null)
        {
            return false;
        }

        List<string> updated = new(DictionaryTerms.Count + 1);
        updated.AddRange(DictionaryTerms);
        updated.Add(sanitized);
        DictionaryTerms = updated.AsReadOnly();
        return true;
    }

    /// <summary>Removes an exact vocabulary term from the personal dictionary.</summary>
    // macOS: AppState+UsageAndSettings.removeDictionaryTerm
    public void RemoveDictionaryTerm(string? term)
    {
        if (_disposed || term is null)
        {
            return;
        }

        List<string> updated = new(DictionaryTerms.Count);
        bool removed = false;
        for (int i = 0; i < DictionaryTerms.Count; i++)
        {
            string entry = DictionaryTerms[i];
            if (string.Equals(entry, term, StringComparison.Ordinal))
            {
                removed = true;
                continue;
            }

            updated.Add(entry);
        }

        if (removed)
        {
            DictionaryTerms = updated.AsReadOnly();
        }
    }

    /// <summary>Attempts to add <see cref="NewDictionaryWord"/> and clears the input when accepted or blocked.</summary>
    // macOS: VocabularyTabView.addDictionaryWord
    public void AddDictionaryTermFromUi()
    {
        if (_disposed)
        {
            return;
        }

        string raw = NewDictionaryWord;
        if (AddDictionaryTerm(raw)
            || IsBlacklistedTerm(raw)
            || raw.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase))
        {
            NewDictionaryWord = string.Empty;
        }
    }

    /// <summary>Switches to Preferences and triggers scrolling to the shortcut settings card.</summary>
    // macOS: AppState.navigateToShortcutSettings
    public void NavigateToShortcutSettings()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HubTab.Preferences;
        ScrollToShortcutSettingsTrigger++;
    }

    /// <summary>Switches to Preferences and triggers scrolling to the usage settings card.</summary>
    // macOS: AppState.navigateToUsageSettings
    public void NavigateToUsageSettings()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HubTab.Preferences;
        ScrollToUsageSettingsTrigger++;
    }

    /// <summary>Starts a background Svaram Cloud connectivity check with a 10-second UI timeout.</summary>
    // macOS: AppState+Transforms.checkCloudConnection
    public void CheckCloudConnection() =>
        _ = CheckCloudConnectionInternalAsync(observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Verifies Svaram Cloud connectivity with a 10-second UI timeout and updates <see cref="CloudConnectionState"/>.</summary>
    public Task CheckCloudConnectionAsync(CancellationToken cancellationToken = default) =>
        CheckCloudConnectionInternalAsync(observeCallerCancellation: true, cancellationToken);

    private async Task CheckCloudConnectionInternalAsync(bool observeCallerCancellation, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        Guid runToken = Guid.NewGuid();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        CancellationTokenSource? previousCts;

        using (_cloudCheckLock.EnterScope())
        {
            if (_disposed)
            {
                runCts.Dispose();
                return;
            }

            previousCts = _cloudCheckCts;
            _cloudCheckCts = runCts;
            _cloudCheckRunToken = runToken;
        }

        CancelAndDispose(ref previousCts);
        CloudConnectionState = CloudConnectionState.Checking;
        DateTimeOffset startClock = _timeProvider.GetUtcNow();

        try
        {
            IReadOnlyList<string> models = await _composeClient
                .VerifyBackendConnectivityAsync(CloudCheckTimeout, runCts.Token)
                .ConfigureAwait(false);

            if (runCts.IsCancellationRequested || !IsCurrentCloudCheckToken(runToken))
            {
                if (observeCallerCancellation && cancellationToken.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return;
            }

            string[] sortedModels = models
                .OrderBy(static m => m, StringComparer.Ordinal)
                .ToArray();

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested || !IsCurrentCloudCheckToken(runToken))
                {
                    return;
                }

                FetchedRemoteModels = sortedModels;
                CloudConnectionState = CloudConnectionState.Connected(sortedModels.Length);
            }, CancellationToken.None).ConfigureAwait(false);

            EmitLog("cloud_check_completed", durationMs: ElapsedMs(startClock), statusCode: 200);
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed && IsCurrentCloudCheckToken(runToken))
                {
                    CloudConnectionState = CloudConnectionState.Idle;
                }
            }, CancellationToken.None).ConfigureAwait(false);

            throw;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer check or disposal.
        }
        catch (Exception ex)
        {
            if (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested || !IsCurrentCloudCheckToken(runToken))
            {
                return;
            }

            int? statusCode = (ex as ComposeServiceException)?.HttpStatusCode;
            EmitLog("cloud_check_failed", durationMs: ElapsedMs(startClock), statusCode: statusCode);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested || !IsCurrentCloudCheckToken(runToken))
                {
                    return;
                }

                CloudConnectionState = CloudConnectionState.Error(ex.Message);
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            using (_cloudCheckLock.EnterScope())
            {
                if (ReferenceEquals(_cloudCheckCts, runCts))
                {
                    _cloudCheckCts = null;
                }

                if (_cloudCheckRunToken == runToken)
                {
                    _cloudCheckRunToken = null;
                }
            }

            runCts.Dispose();
        }
    }

    private bool IsCurrentCloudCheckToken(Guid runToken)
    {
        using (_cloudCheckLock.EnterScope())
        {
            return _cloudCheckRunToken == runToken;
        }
    }
}
