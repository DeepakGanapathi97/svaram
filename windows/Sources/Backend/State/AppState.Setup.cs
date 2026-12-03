using Svaram.Audio;
using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    /// <summary>Title for the microphone permission row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.microphone)
    public const string SetupMicrophoneTitle = "Allow the microphone";

    /// <summary>Detail copy for the microphone permission row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.microphone)
    public const string SetupMicrophoneDetail = "Svaram listens only while you are dictating.";

    /// <summary>Title for the Windows pasting readiness row in Setup.</summary>
    // Windows: Replaces macOS "Allow pasting" copy without Accessibility prompts.
    public const string SetupPastingTitle = "Paste into apps";

    /// <summary>Detail copy explaining Ctrl+V pasting and elevated-app limitations on Windows.</summary>
    // Windows: Explains Ctrl+V and administrator-app fallback without mentioning macOS.
    public const string SetupPastingDetail = "Svaram pastes with Ctrl+V and cannot paste into apps running as administrator.";

    /// <summary>Detail copy when the global shortcut hook could not be registered on Windows.</summary>
    // Windows: Surfaces hook installation failure in Setup while keeping plain language.
    public const string SetupPastingHookFailedDetail = "The global shortcut could not be started. Svaram pastes with Ctrl+V and cannot paste into apps running as administrator.";

    /// <summary>Title for the shortcut selection row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.shortcut)
    public const string SetupShortcutTitle = "Choose your shortcut";

    /// <summary>Detail copy for the shortcut selection row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.shortcut)
    public const string SetupShortcutDetail = "Hold it to speak and release to stop, or double-tap to lock hands-free.";

    /// <summary>Title for the AI engine setup card in Setup.</summary>
    public const string SetupChooseEngineTitle = "Choose AI engine";

    /// <summary>Detail copy for the AI engine setup card in Setup.</summary>
    public const string SetupChooseEngineDetail = "Use open-source models offline on your PC or Gemini with your own key.";

    /// <summary>Title for the first-dictation verification row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.tryIt)
    public const string SetupTryItTitle = "Try a dictation";

    /// <summary>Detail copy for the first-dictation verification row in Setup.</summary>
    // macOS: AppState+Setup.setupSteps (.tryIt)
    public const string SetupTryItDetail = "Say a sentence in Studio and watch it appear in the draft.";

    /// <summary>Readiness badge label shown when pasting and shortcut hooks are active.</summary>
    // macOS: ShortcutIntegrationCardView "Pasting ready"
    public const string PastingReadyStatus = "Pasting ready";

    /// <summary>Readiness badge label shown when the global shortcut hook failed to install.</summary>
    // Windows: Exposed to UI when WH_KEYBOARD_LL hook installation fails.
    public const string PastingUnavailableStatus = "Shortcut unavailable";

    private bool _hasCompletedSetup;
    private bool _hasDictatedOnce;
    private bool _isHotkeyHookInstalled = true;

    /// <summary>Gets whether initial setup has completed.</summary>
    // macOS: AppState.hasCompletedSetup
    public bool HasCompletedSetup
    {
        get => _hasCompletedSetup;
        private set
        {
            if (SetProperty(ref _hasCompletedSetup, value))
            {
                _settingsStore.SetHasCompletedSetup(value);
                OnPropertyChanged(nameof(SetupSteps));
            }
        }
    }

    /// <summary>Gets whether the user has completed at least one dictation.</summary>
    // macOS: AppState.hasDictatedOnce
    public bool HasDictatedOnce
    {
        get => _hasDictatedOnce;
        private set
        {
            if (SetProperty(ref _hasDictatedOnce, value))
            {
                _settingsStore.SetHasDictatedOnce(value);
                OnPropertyChanged(nameof(SetupSteps));
            }
        }
    }

    /// <summary>Gets whether microphone capture permission is currently granted.</summary>
    public bool IsMicrophonePermissionGranted =>
        _audioCapture.PermissionState == MicrophonePermissionState.Granted;

    /// <summary>Gets whether the global hotkey hook installed successfully.</summary>
    public bool IsHotkeyHookInstalled
    {
        get => _isHotkeyHookInstalled;
        private set
        {
            if (SetProperty(ref _isHotkeyHookInstalled, value))
            {
                OnPropertyChanged(nameof(IsPastingReady));
                OnPropertyChanged(nameof(PastingStatusLabel));
                OnPropertyChanged(nameof(SetupSteps));
            }
        }
    }

    /// <summary>Gets whether Svaram can paste into active apps (always ready on Windows unless the hotkey hook failed).</summary>
    // Windows: Replaces macOS isAccessibilityTrusted; Windows Ctrl+V requires no Accessibility permission unless the hook failed.
    public bool IsPastingReady => IsHotkeyHookInstalled;

    /// <summary>Gets the user-facing pasting readiness status label for Setup and Preferences.</summary>
    public string PastingStatusLabel =>
        IsPastingReady ? PastingReadyStatus : PastingUnavailableStatus;

    /// <summary>Gets the four onboarding setup steps with their live completion status.</summary>
    // macOS: AppState+Setup.setupSteps
    public IReadOnlyList<SetupStep> SetupSteps =>
    [
        new SetupStep(
            Id: SetupStepID.Microphone,
            Title: SetupMicrophoneTitle,
            Detail: SetupMicrophoneDetail,
            IsComplete: IsMicrophonePermissionGranted),
        new SetupStep(
            Id: SetupStepID.Accessibility,
            Title: SetupPastingTitle,
            Detail: IsPastingReady ? SetupPastingDetail : SetupPastingHookFailedDetail,
            IsComplete: IsPastingReady),
        new SetupStep(
            Id: SetupStepID.Shortcut,
            Title: SetupShortcutTitle,
            Detail: SetupShortcutDetail,
            IsComplete: true),
        new SetupStep(
            Id: SetupStepID.TryIt,
            Title: SetupTryItTitle,
            Detail: SetupTryItDetail,
            IsComplete: HasDictatedOnce),
    ];

    /// <summary>Opens Setup on the first launch; afterwards opens Studio.</summary>
    // macOS: AppState+Setup.prepareLaunchTab
    public void PrepareLaunchTab()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HasCompletedSetup ? HubTab.Studio : HubTab.Guide;
    }

    /// <summary>Reopens Setup from the help button or tray menu.</summary>
    // macOS: AppState+Setup.openSetup
    public void OpenSetup()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HubTab.Guide;
    }

    /// <summary>Marks setup as complete and switches to Studio so Setup does not open automatically on future launches.</summary>
    // macOS: AppState+Setup.completeSetup
    public void CompleteSetup()
    {
        if (_disposed)
        {
            return;
        }

        HasCompletedSetup = true;
        SelectedTab = HubTab.Studio;
    }

    /// <summary>Requests microphone permission through <see cref="IAudioCapture"/> and refreshes Setup step readiness.</summary>
    // macOS: AppState.requestMicrophonePermission
    public async Task<bool> RequestMicrophonePermissionAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        MicrophonePermissionState state = await _audioCapture.RequestPermissionAsync(cancellationToken).ConfigureAwait(false);
        await _uiDispatcher.InvokeAsync(() =>
        {
            if (!_disposed)
            {
                OnPropertyChanged(nameof(IsMicrophonePermissionGranted));
                OnPropertyChanged(nameof(SetupSteps));
            }
        }, CancellationToken.None).ConfigureAwait(false);
        return state == MicrophonePermissionState.Granted;
    }

    /// <summary>Refreshes cached microphone permission state and notifies Setup checklist observers.</summary>
    public void RefreshMicrophonePermissionState()
    {
        if (_disposed)
        {
            return;
        }

        _audioCapture.RefreshPermissionState();
        OnPropertyChanged(nameof(IsMicrophonePermissionGranted));
        OnPropertyChanged(nameof(SetupSteps));
    }

    /// <summary>Updates pasting readiness based on whether the platform keyboard hook installed cleanly.</summary>
    public void UpdateHotkeyHookStatus(bool isInstalled)
    {
        if (_disposed)
        {
            return;
        }

        IsHotkeyHookInstalled = isInstalled;
    }
}
