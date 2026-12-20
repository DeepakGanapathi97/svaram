using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Pure state machine translating Windows keyboard hook events into dictation start, stop, cancel, suppress, and mask-key decisions.</summary>
public sealed class HotkeyStateMachine
{
    /// <summary>Minimum physical hold duration on key-up that stops Push-to-Talk directly.</summary>
    // macOS: GlobalHotkeyService.holdThreshold (0.25)
    public static readonly TimeSpan HoldThreshold = TimeSpan.FromSeconds(0.25);

    /// <summary>Maximum gap after a short release to accept a second tap as double-tap lock.</summary>
    // macOS: GlobalHotkeyService.doubleTapWindow (0.35)
    public static readonly TimeSpan DoubleTapWindow = TimeSpan.FromSeconds(0.35);

    /// <summary>Minimum elapsed time after start or double-tap lock before a tap can stop recording.</summary>
    // macOS: GlobalHotkeyService.flutterGuardWindow (0.25)
    public static readonly TimeSpan FlutterGuardWindow = TimeSpan.FromSeconds(0.25);

    /// <summary>Window after start during which pressing another key while holding the trigger cancels as a chord.</summary>
    // macOS: GlobalHotkeyService.chordCancelWindow (0.8)
    public static readonly TimeSpan ChordCancelWindow = TimeSpan.FromSeconds(0.8);

    private static readonly HotkeyDecision StartDecision = new(
        Start: true,
        PromoteToLocked: false,
        Stop: false,
        Cancel: false,
        Suppress: false,
        SendMaskKey: false);

    private static readonly HotkeyDecision CancelSilentAndStartDecision = new(
        Start: true,
        PromoteToLocked: false,
        Stop: false,
        Cancel: true,
        Suppress: false,
        SendMaskKey: false,
        CancelSilently: true);

    private static readonly HotkeyDecision PromoteDecision = new(
        Start: false,
        PromoteToLocked: true,
        Stop: false,
        Cancel: false,
        Suppress: false,
        SendMaskKey: false);

    private static readonly HotkeyDecision StopDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: true,
        Cancel: false,
        Suppress: false,
        SendMaskKey: false);

    private static readonly HotkeyDecision CancelDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: false,
        Cancel: true,
        Suppress: false,
        SendMaskKey: false,
        CancelSilently: false);

    private static readonly HotkeyDecision CancelSilentDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: false,
        Cancel: true,
        Suppress: false,
        SendMaskKey: false,
        CancelSilently: true);

    private static readonly HotkeyDecision ScheduleTimeoutDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: false,
        Cancel: false,
        Suppress: false,
        SendMaskKey: false,
        ScheduleDoubleTapTimeout: true);

    private static readonly HotkeyDecision MaskOnlyDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: false,
        Cancel: false,
        Suppress: false,
        SendMaskKey: true);

    private readonly Func<bool> _isRecording;
    private readonly Func<bool> _isSessionActive;
    private readonly Func<bool> _isLocked;
    private readonly TimeProvider _timeProvider;

    private readonly HashSet<int> _pressedVirtualKeys = [];
    private readonly HashSet<int> _suppressedReleaseVks = [];
    private HotkeyOption _selectedHotkey;
    private CustomHotkeyBinding? _customHotkey;
    private bool _isHotkeyPhysicallyDown;
    private bool _pendingMaskKey;
    private DateTimeOffset? _pressDownTime;
    private DateTimeOffset? _sessionStartTime;
    private DateTimeOffset? _lockStartTime;
    private DateTimeOffset? _pendingDoubleTapDeadline;
    private bool _isLockedSession;
    private bool _ignoreReleaseUntilNextPress;

    private bool _leftCtrlDown;
    private bool _rightCtrlDown;
    private bool _genericCtrlDown;
    private bool _leftWinDown;
    private bool _rightWinDown;
    private bool _leftShiftDown;
    private bool _rightShiftDown;
    private bool _genericShiftDown;
    private bool _rightAltExtendedDown;
    private bool _rightCtrlExtendedDown;

    /// <summary>Initializes a new hotkey state machine with optional state callbacks and clock.</summary>
    public HotkeyStateMachine(
        HotkeyOption selectedHotkey = HotkeyOptionExtensions.Default,
        Func<bool>? isRecording = null,
        Func<bool>? isSessionActive = null,
        TimeProvider? timeProvider = null,
        Func<bool>? isLocked = null)
    {
        _selectedHotkey = selectedHotkey;
        _isRecording = isRecording ?? (static () => false);
        _isSessionActive = isSessionActive ?? _isRecording;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _isLocked = isLocked ?? (static () => false);
    }

    /// <summary>Gets or sets the active Windows hotkey shortcut option.</summary>
    public HotkeyOption SelectedHotkey
    {
        get => _selectedHotkey;
        set
        {
            if (_selectedHotkey != value)
            {
                _selectedHotkey = value;
                if (_customHotkey is null)
                {
                    _isHotkeyPhysicallyDown = false;
                    _pendingMaskKey = false;
                    ClearSessionTracking();
                    _ignoreReleaseUntilNextPress = false;
                }
            }
        }
    }

    /// <summary>Gets or sets an optional custom hotkey binding overriding <see cref="SelectedHotkey"/>.</summary>
    public CustomHotkeyBinding? CustomHotkey
    {
        get => _customHotkey;
        set
        {
            if (!Equals(_customHotkey, value))
            {
                _customHotkey = value;
                _isHotkeyPhysicallyDown = false;
                _pendingMaskKey = false;
                _suppressedReleaseVks.Clear();
                ClearSessionTracking();
                _ignoreReleaseUntilNextPress = false;
            }
        }
    }

    /// <summary>Gets a value indicating whether the active hotkey trigger is currently physically held down.</summary>
    public bool IsHotkeyPhysicallyDown => _isHotkeyPhysicallyDown;

    /// <summary>Gets a value indicating whether any modifier key associated with the active shortcut is currently pressed.</summary>
    public bool AreTriggerModifiersPressed => _customHotkey is { } custom
        ? custom.KeyCodes.Any(vk => HotkeyKeyCatalog.IsModifier(vk) && _pressedVirtualKeys.Contains(vk))
        : _selectedHotkey switch
        {
            HotkeyOption.CtrlWin => IsAnyCtrlDown || IsAnyWinDown,
            HotkeyOption.RightAlt => _rightAltExtendedDown,
            HotkeyOption.RightCtrl => _rightCtrlExtendedDown,
            _ => false,
        };

    private bool IsAnyCtrlDown => _leftCtrlDown || _rightCtrlDown || _genericCtrlDown;

    private bool IsAnyWinDown => _leftWinDown || _rightWinDown;

    private bool IsAnyShiftDown => _leftShiftDown || _rightShiftDown || _genericShiftDown;

    /// <summary>Processes one normalized keyboard event and emits lifecycle, suppression, and mask-key decisions.</summary>
    public HotkeyDecision ProcessKeyEvent(HotkeyKeyEvent keyEvent)
    {
        if (keyEvent.IsInjected)
        {
            return default;
        }

        if (keyEvent.VirtualKey == VirtualKeys.LeftControl
            && keyEvent.ScanCode == VirtualKeys.AltGrSyntheticLeftControlScanCode)
        {
            return default;
        }

        DateTimeOffset now = keyEvent.Timestamp ?? _timeProvider.GetUtcNow();
        int normalizedVk = HotkeyKeyCatalog.NormalizeVirtualKey(keyEvent.VirtualKey, keyEvent.ScanCode, keyEvent.IsExtended);
        bool wasKeyAlreadyDown = normalizedVk > 0 && _pressedVirtualKeys.Contains(normalizedVk);
        if (normalizedVk > 0)
        {
            if (keyEvent.IsKeyDown)
            {
                _pressedVirtualKeys.Add(normalizedVk);
            }
            else
            {
                _pressedVirtualKeys.Remove(normalizedVk);
            }
        }

        bool wasCtrlAndWinDown = IsAnyCtrlDown && IsAnyWinDown;
        bool wasRightAltExtendedDown = _rightAltExtendedDown;
        bool wasRightCtrlExtendedDown = _rightCtrlExtendedDown;
        UpdateModifierState(keyEvent);

        if (keyEvent.VirtualKey == VirtualKeys.Escape)
        {
            if (!keyEvent.IsKeyDown)
            {
                return default;
            }

            bool active = _isSessionActive() || _isRecording() || _pendingDoubleTapDeadline is not null;
            _isHotkeyPhysicallyDown = false;
            _pendingMaskKey = false;
            _suppressedReleaseVks.Clear();
            ClearSessionTracking();
            _ignoreReleaseUntilNextPress = false;
            return active ? CancelDecision : default;
        }

        if (_customHotkey is { } custom)
        {
            return ProcessCustomHotkeyEvent(keyEvent, normalizedVk, wasKeyAlreadyDown, custom, now);
        }

        return _selectedHotkey switch
        {
            HotkeyOption.CtrlWin => ProcessCtrlWinEvent(keyEvent, wasCtrlAndWinDown, now),
            HotkeyOption.RightAlt => ProcessRightAltEvent(keyEvent, wasRightAltExtendedDown, now),
            HotkeyOption.RightCtrl => ProcessRightCtrlEvent(keyEvent, wasRightCtrlExtendedDown, now),
            _ => default,
        };
    }

    /// <summary>Expires an awaiting isolated single tap once the double-tap window has elapsed.</summary>
    public HotkeyDecision ExpirePendingDoubleTap(DateTimeOffset? timestamp = null)
    {
        if (_pendingDoubleTapDeadline is not { } deadline || _isHotkeyPhysicallyDown || _isLockedSession)
        {
            return default;
        }

        DateTimeOffset now = timestamp ?? _timeProvider.GetUtcNow();
        if (now < deadline)
        {
            return default;
        }

        bool active = _isRecording() || _isSessionActive();
        ClearSessionTracking();
        return active ? CancelSilentDecision : default;
    }

    /// <summary>Clears transient double-tap/lock tracking after a UI stop or cancel without forgetting physical key state.</summary>
    public void ResetInteractionState()
    {
        ClearSessionTracking();
        _ignoreReleaseUntilNextPress = _isHotkeyPhysicallyDown;
    }

    /// <summary>Clears held-key, pending-mask, and modifier-tracking state.</summary>
    public void Reset()
    {
        _isHotkeyPhysicallyDown = false;
        _pendingMaskKey = false;
        ClearSessionTracking();
        _ignoreReleaseUntilNextPress = false;
        _leftCtrlDown = false;
        _rightCtrlDown = false;
        _genericCtrlDown = false;
        _leftWinDown = false;
        _rightWinDown = false;
        _leftShiftDown = false;
        _rightShiftDown = false;
        _genericShiftDown = false;
        _rightAltExtendedDown = false;
        _rightCtrlExtendedDown = false;
        _pressedVirtualKeys.Clear();
        _suppressedReleaseVks.Clear();
    }

    private HotkeyDecision ProcessCustomHotkeyEvent(
        HotkeyKeyEvent keyEvent,
        int normalizedVk,
        bool wasKeyAlreadyDown,
        CustomHotkeyBinding custom,
        DateTimeOffset now)
    {
        bool isPartOfBinding = custom.KeyCodes.Contains(normalizedVk);
        bool isNonModifierTarget = isPartOfBinding && !HotkeyKeyCatalog.IsModifier(normalizedVk);

        if (!isPartOfBinding)
        {
            bool modifierOnlyBinding = custom.KeyCodes.All(HotkeyKeyCatalog.IsModifier);
            return modifierOnlyBinding ? TryCancelChord(keyEvent, now) : default;
        }

        bool allTargetsDown = custom.KeyCodes.All(_pressedVirtualKeys.Contains);
        bool hasUnrelatedKeys = _pressedVirtualKeys.Any(vk => !custom.KeyCodes.Contains(vk));

        if (keyEvent.IsKeyDown)
        {
            if (wasKeyAlreadyDown && _isHotkeyPhysicallyDown)
            {
                bool keepSuppressed = isNonModifierTarget && _suppressedReleaseVks.Contains(normalizedVk);
                return keepSuppressed ? new HotkeyDecision(false, false, false, false, Suppress: true, false) : default;
            }

            if (allTargetsDown && !hasUnrelatedKeys && !_isHotkeyPhysicallyDown)
            {
                bool needsMask = custom.KeyCodes.Any(static vk => HotkeyKeyCatalog.IsWinKey(vk) || HotkeyKeyCatalog.IsAltKey(vk));
                HotkeyDecision downDecision = ProcessTriggerTransition(isDown: true, requestMaskKeyOnRelease: needsMask, now);
                if (isNonModifierTarget)
                {
                    _suppressedReleaseVks.Add(normalizedVk);
                    downDecision = downDecision with { Suppress = true };
                }

                return downDecision;
            }

            return default;
        }

        bool suppressRelease = _suppressedReleaseVks.Remove(normalizedVk);
        bool sendMask = false;
        if (_pendingMaskKey && (HotkeyKeyCatalog.IsWinKey(normalizedVk) || HotkeyKeyCatalog.IsAltKey(normalizedVk)))
        {
            sendMask = true;
            _pendingMaskKey = false;
        }

        HotkeyDecision upDecision = default;
        if (_isHotkeyPhysicallyDown && !allTargetsDown)
        {
            upDecision = ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now);
        }

        if (sendMask)
        {
            upDecision = upDecision with { SendMaskKey = true };
        }

        if (suppressRelease)
        {
            upDecision = upDecision with { Suppress = true };
        }

        return upDecision;
    }

    private HotkeyDecision ProcessCtrlWinEvent(HotkeyKeyEvent keyEvent, bool wasCtrlAndWinDown, DateTimeOffset now)
    {
        if (IsCtrlKey(keyEvent.VirtualKey) || IsWinKey(keyEvent.VirtualKey))
        {
            if (IsAnyCtrlDown && IsAnyWinDown)
            {
                return keyEvent.IsKeyDown && !_isHotkeyPhysicallyDown && !wasCtrlAndWinDown
                    ? ProcessTriggerTransition(isDown: true, requestMaskKeyOnRelease: true, now)
                    : default;
            }

            bool sendMask = false;
            if (!keyEvent.IsKeyDown && IsWinKey(keyEvent.VirtualKey) && _pendingMaskKey && !IsAnyWinDown)
            {
                sendMask = true;
                _pendingMaskKey = false;
            }

            HotkeyDecision releaseDecision = _isHotkeyPhysicallyDown
                ? ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now)
                : default;

            return sendMask ? releaseDecision with { SendMaskKey = true } : releaseDecision;
        }

        return TryCancelChord(keyEvent, now);
    }

    private HotkeyDecision ProcessRightAltEvent(HotkeyKeyEvent keyEvent, bool wasRightAltExtendedDown, DateTimeOffset now)
    {
        if (_isHotkeyPhysicallyDown && (IsAnyCtrlDown || IsAnyShiftDown))
        {
            bool active = _isSessionActive() || _isRecording() || _pendingDoubleTapDeadline is not null;
            _isHotkeyPhysicallyDown = false;
            _pendingMaskKey = false;
            ClearSessionTracking();
            _ignoreReleaseUntilNextPress = false;
            return active ? CancelSilentDecision : default;
        }

        if (keyEvent.VirtualKey == VirtualKeys.RightMenu && keyEvent.IsExtended)
        {
            if (keyEvent.IsKeyDown)
            {
                if (IsAnyCtrlDown || IsAnyShiftDown || _isHotkeyPhysicallyDown || wasRightAltExtendedDown)
                {
                    return default;
                }

                return ProcessTriggerTransition(isDown: true, requestMaskKeyOnRelease: true, now);
            }

            bool sendMask = _pendingMaskKey;
            _pendingMaskKey = false;
            HotkeyDecision releaseDecision = _isHotkeyPhysicallyDown
                ? ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now)
                : default;

            return sendMask ? releaseDecision with { SendMaskKey = true } : releaseDecision;
        }

        return TryCancelChord(keyEvent, now);
    }

    private HotkeyDecision ProcessRightCtrlEvent(HotkeyKeyEvent keyEvent, bool wasRightCtrlExtendedDown, DateTimeOffset now)
    {
        if (keyEvent.VirtualKey == VirtualKeys.RightControl && keyEvent.IsExtended)
        {
            if (keyEvent.IsKeyDown)
            {
                return !_isHotkeyPhysicallyDown && !wasRightCtrlExtendedDown
                    ? ProcessTriggerTransition(isDown: true, requestMaskKeyOnRelease: false, now)
                    : default;
            }

            if (_isHotkeyPhysicallyDown)
            {
                return ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now);
            }

            return default;
        }

        return TryCancelChord(keyEvent, now);
    }

    private HotkeyDecision ProcessTriggerTransition(bool isDown, bool requestMaskKeyOnRelease, DateTimeOffset now)
    {
        if (isDown)
        {
            bool expiredPending = false;
            if (_pendingDoubleTapDeadline is { } pendingDeadline && now > pendingDeadline)
            {
                expiredPending = _isRecording() || _isSessionActive();
                ClearSessionTracking();
            }

            _isHotkeyPhysicallyDown = true;
            _pendingMaskKey = requestMaskKeyOnRelease;
            _pressDownTime = now;

            if (_pendingDoubleTapDeadline is not null)
            {
                _pendingDoubleTapDeadline = null;
                if (_isRecording() || _isSessionActive())
                {
                    _isLockedSession = true;
                    _lockStartTime = now;
                    _ignoreReleaseUntilNextPress = false;
                    return PromoteDecision;
                }
            }

            if (!expiredPending && _isRecording())
            {
                if ((_lockStartTime ?? _sessionStartTime) is { } guardOrigin && (now - guardOrigin) < FlutterGuardWindow)
                {
                    return default;
                }

                ClearSessionTracking();
                _ignoreReleaseUntilNextPress = true;
                return StopDecision;
            }

            ClearSessionTracking();
            _pressDownTime = now;
            _sessionStartTime = now;
            _ignoreReleaseUntilNextPress = false;
            return expiredPending ? CancelSilentAndStartDecision : StartDecision;
        }

        _isHotkeyPhysicallyDown = false;
        TimeSpan heldDuration = _pressDownTime is { } pressedAt ? now - pressedAt : TimeSpan.Zero;
        _pressDownTime = null;

        if (_ignoreReleaseUntilNextPress)
        {
            _ignoreReleaseUntilNextPress = false;
            return default;
        }

        bool recording = _isRecording();
        bool active = recording || _isSessionActive();
        bool locked = _isLockedSession || _isLocked();

        if (!active)
        {
            ClearSessionTracking();
            return default;
        }

        if (locked)
        {
            return default;
        }

        if (heldDuration >= HoldThreshold)
        {
            ClearSessionTracking();
            return StopDecision;
        }

        _pendingDoubleTapDeadline = now + DoubleTapWindow;
        return ScheduleTimeoutDecision;
    }

    private HotkeyDecision TryCancelChord(HotkeyKeyEvent keyEvent, DateTimeOffset now)
    {
        bool active = _isRecording() || _isSessionActive() || _pendingDoubleTapDeadline is not null;
        if (keyEvent.IsKeyDown && _isHotkeyPhysicallyDown && active)
        {
            TimeSpan heldSoFar = _sessionStartTime is { } start ? now - start : TimeSpan.Zero;
            if (heldSoFar < ChordCancelWindow)
            {
                _isHotkeyPhysicallyDown = false;
                _pendingMaskKey = false;
                ClearSessionTracking();
                _ignoreReleaseUntilNextPress = false;
                return CancelSilentDecision;
            }
        }

        return default;
    }

    private void ClearSessionTracking()
    {
        _pressDownTime = null;
        _sessionStartTime = null;
        _lockStartTime = null;
        _pendingDoubleTapDeadline = null;
        _isLockedSession = false;
    }

    private void UpdateModifierState(HotkeyKeyEvent keyEvent)
    {
        bool down = keyEvent.IsKeyDown;
        switch (keyEvent.VirtualKey)
        {
            case VirtualKeys.LeftControl:
                _leftCtrlDown = down;
                break;
            case VirtualKeys.RightControl:
                _rightCtrlDown = down;
                _rightCtrlExtendedDown = down && keyEvent.IsExtended;
                break;
            case VirtualKeys.Control:
                _genericCtrlDown = down;
                break;
            case VirtualKeys.LeftWin:
                _leftWinDown = down;
                break;
            case VirtualKeys.RightWin:
                _rightWinDown = down;
                break;
            case VirtualKeys.LeftShift:
                _leftShiftDown = down;
                break;
            case VirtualKeys.RightShift:
                _rightShiftDown = down;
                break;
            case VirtualKeys.Shift:
                _genericShiftDown = down;
                break;
            case VirtualKeys.RightMenu:
                _rightAltExtendedDown = down && keyEvent.IsExtended;
                break;
        }
    }

    private static bool IsCtrlKey(int vk) =>
        vk is VirtualKeys.LeftControl or VirtualKeys.RightControl or VirtualKeys.Control;

    private static bool IsWinKey(int vk) =>
        vk is VirtualKeys.LeftWin or VirtualKeys.RightWin;
}
