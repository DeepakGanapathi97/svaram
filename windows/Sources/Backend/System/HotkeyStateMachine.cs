using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Pure state machine translating Windows keyboard hook events into dictation start, stop, cancel, suppress, and mask-key decisions.</summary>
public sealed class HotkeyStateMachine
{
    /// <summary>Minimum elapsed time after start before another press can stop recording.</summary>
    // macOS: GlobalHotkeyService.processTriggerTransition (< 0.25)
    public static readonly TimeSpan FlutterGuardWindow = TimeSpan.FromSeconds(0.25);

    /// <summary>Window after start during which pressing another key while holding the trigger cancels as a chord.</summary>
    // macOS: GlobalHotkeyService.processKeyDown (< 0.8)
    public static readonly TimeSpan ChordCancelWindow = TimeSpan.FromSeconds(0.8);

    private static readonly HotkeyDecision StartDecision = new(
        Start: true,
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
        SendMaskKey: false);

    private static readonly HotkeyDecision MaskOnlyDecision = new(
        Start: false,
        PromoteToLocked: false,
        Stop: false,
        Cancel: false,
        Suppress: false,
        SendMaskKey: true);

    private readonly Func<bool> _isRecording;
    private readonly Func<bool> _isSessionActive;
    private readonly TimeProvider _timeProvider;

    private HotkeyOption _selectedHotkey;
    private bool _isHotkeyPhysicallyDown;
    private bool _pendingMaskKey;
    private DateTimeOffset? _sessionStartTime;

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
        TimeProvider? timeProvider = null)
    {
        _selectedHotkey = selectedHotkey;
        _isRecording = isRecording ?? (static () => false);
        _isSessionActive = isSessionActive ?? _isRecording;
        _timeProvider = timeProvider ?? TimeProvider.System;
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
                _isHotkeyPhysicallyDown = false;
                _pendingMaskKey = false;
            }
        }
    }

    /// <summary>Gets a value indicating whether the active hotkey trigger is currently physically held down.</summary>
    public bool IsHotkeyPhysicallyDown => _isHotkeyPhysicallyDown;

    /// <summary>Gets a value indicating whether any modifier key associated with the active shortcut is currently pressed.</summary>
    public bool AreTriggerModifiersPressed => _selectedHotkey switch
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

            bool active = _isSessionActive();
            _isHotkeyPhysicallyDown = false;
            _sessionStartTime = null;
            _pendingMaskKey = false;
            return active ? CancelDecision : default;
        }

        return _selectedHotkey switch
        {
            HotkeyOption.CtrlWin => ProcessCtrlWinEvent(keyEvent, wasCtrlAndWinDown, now),
            HotkeyOption.RightAlt => ProcessRightAltEvent(keyEvent, wasRightAltExtendedDown, now),
            HotkeyOption.RightCtrl => ProcessRightCtrlEvent(keyEvent, wasRightCtrlExtendedDown, now),
            _ => default,
        };
    }

    /// <summary>Clears held-key, pending-mask, and modifier-tracking state.</summary>
    public void Reset()
    {
        _isHotkeyPhysicallyDown = false;
        _pendingMaskKey = false;
        _sessionStartTime = null;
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

            if (_isHotkeyPhysicallyDown)
            {
                ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now);
            }

            return sendMask ? MaskOnlyDecision : default;
        }

        return TryCancelChord(keyEvent, now);
    }

    private HotkeyDecision ProcessRightAltEvent(HotkeyKeyEvent keyEvent, bool wasRightAltExtendedDown, DateTimeOffset now)
    {
        if (_isHotkeyPhysicallyDown && (IsAnyCtrlDown || IsAnyShiftDown))
        {
            _isHotkeyPhysicallyDown = false;
            _sessionStartTime = null;
            _pendingMaskKey = false;
            return _isSessionActive() ? CancelDecision : default;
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
            if (_isHotkeyPhysicallyDown)
            {
                ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now);
            }

            return sendMask ? MaskOnlyDecision : default;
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
                ProcessTriggerTransition(isDown: false, requestMaskKeyOnRelease: false, now);
            }

            return default;
        }

        return TryCancelChord(keyEvent, now);
    }

    private HotkeyDecision ProcessTriggerTransition(bool isDown, bool requestMaskKeyOnRelease, DateTimeOffset now)
    {
        if (isDown)
        {
            _isHotkeyPhysicallyDown = true;
            _pendingMaskKey = requestMaskKeyOnRelease;

            if (_isRecording())
            {
                if (_sessionStartTime is { } start && (now - start) < FlutterGuardWindow)
                {
                    return default;
                }

                _sessionStartTime = null;
                return StopDecision;
            }

            _sessionStartTime = now;
            return StartDecision;
        }

        _isHotkeyPhysicallyDown = false;
        return default;
    }

    private HotkeyDecision TryCancelChord(HotkeyKeyEvent keyEvent, DateTimeOffset now)
    {
        if (keyEvent.IsKeyDown && _isHotkeyPhysicallyDown && _isRecording())
        {
            TimeSpan heldSoFar = _sessionStartTime is { } start ? now - start : TimeSpan.Zero;
            if (heldSoFar < ChordCancelWindow)
            {
                _isHotkeyPhysicallyDown = false;
                _sessionStartTime = null;
                _pendingMaskKey = false;
                return CancelDecision;
            }
        }

        return default;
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
