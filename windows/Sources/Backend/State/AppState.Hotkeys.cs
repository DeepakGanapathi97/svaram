using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    /// <summary>Starts listening for raw global keyboard events to record a custom dictation shortcut.</summary>
    public void BeginShortcutRecording()
    {
        if (_disposed)
        {
            return;
        }

        CancelAndDispose(ref _shortcutSavedResetCts);
        ShortcutSavedFeedback = false;
        ShortcutRecordingError = null;
        ShortcutRecordingLiveKeys = [];
        IsRecordingShortcut = true;
        _hotkeySource.BeginShortcutCapture(HandleCapturedShortcutEvent);
    }

    /// <summary>Cancels active shortcut recording cleanly and restores normal hotkey listening.</summary>
    public void CancelShortcutRecording()
    {
        IsRecordingShortcut = false;
        ShortcutRecordingLiveKeys = [];
        ShortcutRecordingError = null;
        _hotkeySource.EndShortcutCapture();
    }

    /// <summary>Clears any custom recorded shortcut and reverts to the active preset option.</summary>
    public void ClearCustomHotkey()
    {
        CancelShortcutRecording();
        CustomHotkey = null;
    }

    /// <summary>Validates and applies a candidate recorded key-code sequence, returning an error message if rejected.</summary>
    public bool ApplyRecordedShortcutKeys(IReadOnlyList<int> keyCodes, out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(keyCodes);
        CancelShortcutRecording();

        HotkeyValidationResult validation = CustomHotkeyValidator.Validate(keyCodes);
        if (!validation.IsValid)
        {
            errorMessage = validation.ErrorMessage ?? "Choose a different key or combination.";
            ShortcutRecordingError = errorMessage;
            return false;
        }

        errorMessage = null;
        ShortcutRecordingError = null;

        if (validation.MatchingPreset is { } preset)
        {
            _settingsStore.SetCustomHotkey(null);
            _hotkeySource.CustomHotkey = null;
            if (SetProperty(ref _customHotkey, null, nameof(CustomHotkey)))
            {
                // Presets snap cleanly so matching chips highlight.
            }

            SelectedHotkey = preset;
            NotifyActiveHotkeyProperties();
        }
        else
        {
            CustomHotkey = CustomHotkeyBinding.Create(keyCodes);
        }

        TriggerShortcutSavedFeedback();
        return true;
    }

    internal void HandleCapturedShortcutEvent(IReadOnlyList<int> keysDown, bool isRelease)
    {
        if (_disposed || !IsRecordingShortcut)
        {
            return;
        }

        if (!isRelease && keysDown.Count == 1 && keysDown[0] == HotkeyKeyCatalog.Escape)
        {
            CancelShortcutRecording();
            return;
        }

        if (!isRelease)
        {
            ShortcutRecordingLiveKeys = keysDown.Select(HotkeyKeyCatalog.GetKeyCapLabel).ToArray();
            return;
        }

        if (keysDown.Count > 0)
        {
            _ = ApplyRecordedShortcutKeys(keysDown, out _);
        }
    }

    private void TriggerShortcutSavedFeedback()
    {
        CancelAndDispose(ref _shortcutSavedResetCts);
        ShortcutSavedFeedback = true;

        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        _shortcutSavedResetCts = cts;
        _ = ResetShortcutSavedAfterDelayAsync(cts.Token);
    }

    private async Task ResetShortcutSavedAfterDelayAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(1800), _timeProvider, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        _uiDispatcher.Enqueue(() =>
        {
            if (!_disposed && !ct.IsCancellationRequested)
            {
                ShortcutSavedFeedback = false;
            }
        });
    }
}
