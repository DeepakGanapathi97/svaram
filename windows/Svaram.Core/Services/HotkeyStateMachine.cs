using System;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

public enum HotkeyAction
{
    None,
    StartRecording,
    StopRecording,
    CancelRecording,
    RequestAltMenuMask
}

/// <summary>
/// Deterministic, platform-agnostic Win32 virtual-key hotkey state machine supporting hands-free toggle,
/// flutter debounce, Escape cancellation across capture/processing, AltGr discrimination, and Ctrl+Space state cleanup.
/// </summary>
public sealed class HotkeyStateMachine
{
    public const int VkEscape = 0x1B;
    public const int VkSpace = 0x20;
    public const int VkLControl = 0xA2;
    public const int VkRControl = 0xA3;
    public const int VkLMenu = 0xA4;
    public const int VkRMenu = 0xA5;
    public const int VkLWin = 0x5B;
    public const int VkRWin = 0x5C;

    private bool _isTriggerPhysicallyDown;
    private bool _isLeftCtrlDown;
    private bool _isRightCtrlDown;
    private bool _isLeftAltDown;
    private bool _isRightAltDown;
    private bool _isSpaceDown;
    private bool _isWinDown;

    private DateTimeOffset? _sessionStartTime;
    private DateTimeOffset? _lastSyntheticLeftCtrlTime;

    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;

    public void Reset()
    {
        _isTriggerPhysicallyDown = false;
        _isLeftCtrlDown = false;
        _isRightCtrlDown = false;
        _isLeftAltDown = false;
        _isRightAltDown = false;
        _isSpaceDown = false;
        _isWinDown = false;
        _sessionStartTime = null;
        _lastSyntheticLeftCtrlTime = null;
    }

    public HotkeyAction ProcessKeyEvent(
        int vkCode,
        bool isKeyDown,
        bool isExtended,
        bool isInjected,
        bool isCurrentlyRecording,
        bool isSessionActive,
        DateTimeOffset now)
    {
        if (isInjected) return HotkeyAction.None;

        UpdateModifierTracking(vkCode, isKeyDown, now);

        // Escape cancels whenever any active capture or processing pill session is open
        if (isKeyDown && vkCode == VkEscape)
        {
            _isTriggerPhysicallyDown = false;
            _sessionStartTime = null;
            return (isSessionActive || isCurrentlyRecording) ? HotkeyAction.CancelRecording : HotkeyAction.None;
        }

        // Handle RightAlt -> swallow synthetic AltGr VK_LCONTROL precedes within 25ms cleanly
        bool anyWinDown = _isWinDown;
        bool otherCtrlForAlt = _isRightCtrlDown || (_isLeftCtrlDown && !IsRecentAltGrSyntheticControl(now));

        switch (SelectedHotkey)
        {
            case HotkeyOption.RightAlt:
                if (vkCode == VkRMenu)
                {
                    if (isKeyDown && (anyWinDown || otherCtrlForAlt))
                    {
                        return CancelIfActive(isSessionActive, isCurrentlyRecording);
                    }
                    return ProcessSingleKeyTransition(isKeyDown, requestAltMask: true, isCurrentlyRecording, now);
                }
                break;

            case HotkeyOption.LeftAlt:
                if (vkCode == VkLMenu)
                {
                    if (isKeyDown && (anyWinDown || _isLeftCtrlDown || _isRightCtrlDown))
                    {
                        return CancelIfActive(isSessionActive, isCurrentlyRecording);
                    }
                    return ProcessSingleKeyTransition(isKeyDown, requestAltMask: true, isCurrentlyRecording, now);
                }
                break;

            case HotkeyOption.RightCtrl:
                if (vkCode == VkRControl && isExtended)
                {
                    if (isKeyDown && (anyWinDown || _isLeftAltDown || _isRightAltDown))
                    {
                        return CancelIfActive(isSessionActive, isCurrentlyRecording);
                    }
                    return ProcessSingleKeyTransition(isKeyDown, requestAltMask: false, isCurrentlyRecording, now);
                }
                break;

            case HotkeyOption.CtrlSpace:
                if (vkCode == VkSpace || vkCode == VkLControl || vkCode == VkRControl)
                {
                    bool ctrlDown = _isLeftCtrlDown || _isRightCtrlDown;
                    bool chordDown = ctrlDown && _isSpaceDown && !_isLeftAltDown && !_isRightAltDown && !_isWinDown;
                    return ProcessSingleKeyTransition(chordDown, requestAltMask: false, isCurrentlyRecording, now);
                }
                break;
        }

        // If a standalone trigger key was held and the user immediately chords with another key (< 0.8s),
        // yield back to OS shortcuts (e.g., Alt+Tab, Alt+F4, Ctrl+C).
        if (isKeyDown && _isTriggerPhysicallyDown && isCurrentlyRecording && !IsTriggerKey(vkCode))
        {
            if (_sessionStartTime.HasValue && (now - _sessionStartTime.Value).TotalSeconds < 0.8)
            {
                _isTriggerPhysicallyDown = false;
                _sessionStartTime = null;
                return HotkeyAction.CancelRecording;
            }
        }

        return HotkeyAction.None;
    }

    private void UpdateModifierTracking(int vkCode, bool isKeyDown, DateTimeOffset now)
    {
        switch (vkCode)
        {
            case VkLControl:
                if (isKeyDown && !_isLeftCtrlDown)
                {
                    _lastSyntheticLeftCtrlTime = now;
                }
                _isLeftCtrlDown = isKeyDown;
                break;
            case VkRControl:
                _isRightCtrlDown = isKeyDown;
                break;
            case VkLMenu:
                _isLeftAltDown = isKeyDown;
                break;
            case VkRMenu:
                _isRightAltDown = isKeyDown;
                // On international keyboards AltGr releases both RMENU and LCONTROL
                if (!isKeyDown && IsRecentAltGrSyntheticControl(now))
                {
                    _isLeftCtrlDown = false;
                }
                break;
            case VkSpace:
                _isSpaceDown = isKeyDown;
                break;
            case VkLWin:
            case VkRWin:
                _isWinDown = isKeyDown;
                break;
        }
    }

    private bool IsRecentAltGrSyntheticControl(DateTimeOffset now) =>
        _lastSyntheticLeftCtrlTime.HasValue && (now - _lastSyntheticLeftCtrlTime.Value).TotalMilliseconds <= 35.0;

    private bool IsTriggerKey(int vkCode) => SelectedHotkey switch
    {
        HotkeyOption.RightAlt => vkCode == VkRMenu,
        HotkeyOption.LeftAlt => vkCode == VkLMenu,
        HotkeyOption.RightCtrl => vkCode == VkRControl,
        HotkeyOption.CtrlSpace => vkCode is VkSpace or VkLControl or VkRControl,
        _ => false
    };

    private HotkeyAction CancelIfActive(bool isSessionActive, bool isCurrentlyRecording)
    {
        if (!_isTriggerPhysicallyDown) return HotkeyAction.None;
        _isTriggerPhysicallyDown = false;
        _sessionStartTime = null;
        return (isSessionActive || isCurrentlyRecording) ? HotkeyAction.CancelRecording : HotkeyAction.None;
    }

    private HotkeyAction ProcessSingleKeyTransition(
        bool isDown,
        bool requestAltMask,
        bool isCurrentlyRecording,
        DateTimeOffset now)
    {
        if (isDown && !_isTriggerPhysicallyDown)
        {
            _isTriggerPhysicallyDown = true;

            if (isCurrentlyRecording)
            {
                // Flutter debounce (< 0.25s) prevents double-bounce switches from terminating capture prematurely
                if (_sessionStartTime.HasValue && (now - _sessionStartTime.Value).TotalSeconds < 0.25)
                {
                    return HotkeyAction.None;
                }
                _sessionStartTime = null;
                return HotkeyAction.StopRecording;
            }

            _sessionStartTime = now;
            return HotkeyAction.StartRecording;
        }

        if (!isDown && _isTriggerPhysicallyDown)
        {
            _isTriggerPhysicallyDown = false;
            return requestAltMask ? HotkeyAction.RequestAltMenuMask : HotkeyAction.None;
        }

        return HotkeyAction.None;
    }
}
