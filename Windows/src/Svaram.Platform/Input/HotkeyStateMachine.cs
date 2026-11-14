using Svaram.Core.Models;

namespace Svaram.Platform.Input;

public enum HotkeyAction
{
    None,
    StartRecording,
    StopRecording,
    CancelRecording
}

public readonly record struct KeyEventResult(
    HotkeyAction Action,
    bool ShouldSwallow,
    bool ShouldMaskAlt);

public sealed class HotkeyStateMachine
{
    public const int VkEscape = 0x1B;
    public const int VkMenu = 0x12;
    public const int VkLMenu = 0xA4;
    public const int VkRMenu = 0xA5;
    public const int VkControl = 0x11;
    public const int VkLControl = 0xA2;
    public const int VkRControl = 0xA3;
    public const int VkLShift = 0xA0;
    public const int VkRShift = 0xA1;
    public const int VkShift = 0x10;
    public const int VkLWin = 0x5B;
    public const int VkRWin = 0x5C;

    private static readonly TimeSpan DebounceWindow = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan PushToTalkHoldThreshold = TimeSpan.FromMilliseconds(550);
    private static readonly TimeSpan AltGrPairTolerance = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan AsyncStartGraceWindow = TimeSpan.FromMilliseconds(350);

    private DateTimeOffset? _pressStartedAt;
    private DateTimeOffset? _lastLeftControlDownAt;
    private DateTimeOffset? _lastStartIssuedAt;
    private bool _otherModifierHeld;
    private bool _abortedByChord;

    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
    public bool IsSessionActive { get; private set; }
    public bool IsRecording { get; private set; }
    public bool IsHotkeyPhysicallyDown { get; private set; }
    public DateTimeOffset? SessionStartedAt { get; private set; }

    public void SyncState(bool isRecording, bool isSessionActive, DateTimeOffset? now = null)
    {
        DateTimeOffset current = now ?? DateTimeOffset.UtcNow;
        if (isRecording)
        {
            IsRecording = true;
            IsSessionActive = true;
            SessionStartedAt ??= current;
            _lastStartIssuedAt = null;
            return;
        }

        // Preserve local StartRecording state briefly while coordinator dispatches async WASAPI startup on the UI thread
        if (IsRecording && _lastStartIssuedAt.HasValue && (current - _lastStartIssuedAt.Value) < AsyncStartGraceWindow)
        {
            IsSessionActive = true;
            return;
        }

        IsRecording = false;
        IsSessionActive = isSessionActive;
        SessionStartedAt = null;
    }

    public KeyEventResult ProcessKeyEvent(
        int virtualKey,
        bool isKeyDown,
        bool isInjected,
        DateTimeOffset timestamp,
        int scanCode = 0)
    {
        if (isInjected)
        {
            return new KeyEventResult(HotkeyAction.None, false, false);
        }

        // Track synthetic LeftCtrl injected by Windows AltGr keyboard layouts (always arrives 0-25ms before RMENU)
        if (virtualKey == VkLControl)
        {
            if (isKeyDown)
            {
                _lastLeftControlDownAt = timestamp;
            }
            else
            {
                _lastLeftControlDownAt = null;
            }
        }

        // Escape cancels any active Svaram session (listening, awaiting permission, processing, or visible pill)
        if (virtualKey == VkEscape)
        {
            if (isKeyDown && IsSessionActive)
            {
                ResetPhysicalState();
                IsRecording = false;
                IsSessionActive = false;
                SessionStartedAt = null;
                return new KeyEventResult(HotkeyAction.CancelRecording, ShouldSwallow: true, ShouldMaskAlt: false);
            }
            return new KeyEventResult(HotkeyAction.None, ShouldSwallow: false, ShouldMaskAlt: false);
        }

        bool isTriggerKey = IsTriggerKey(virtualKey, SelectedHotkey);
        bool isModifierKey = IsAnyModifierKey(virtualKey);

        if (!isTriggerKey)
        {
            // Non-trigger modifier held (Shift / Win / opposite Ctrl / opposite Alt)
            if (isModifierKey)
            {
                bool isAltGrPairLControl = SelectedHotkey == HotkeyOption.RightAlt &&
                                           virtualKey == VkLControl &&
                                           scanCode is 0x21D or 0x1D;
                if (!isAltGrPairLControl)
                {
                    _otherModifierHeld = isKeyDown;
                }
            }

            // If user presses ANY other key while holding the trigger (e.g. Alt+Tab, Alt+C), abort hold/cancel accidental start
            if (isKeyDown && IsHotkeyPhysicallyDown && !_abortedByChord)
            {
                _abortedByChord = true;
                if (IsRecording && SessionStartedAt.HasValue && (timestamp - SessionStartedAt.Value) < PushToTalkHoldThreshold)
                {
                    IsRecording = false;
                    IsSessionActive = false;
                    SessionStartedAt = null;
                    return new KeyEventResult(HotkeyAction.CancelRecording, ShouldSwallow: false, ShouldMaskAlt: false);
                }
            }

            return new KeyEventResult(HotkeyAction.None, ShouldSwallow: false, ShouldMaskAlt: false);
        }

        // Check AltGr spurious Ctrl+Alt: if RightAlt is paired with non-AltGr deliberate LCtrl (> 30ms older), treat as chord
        bool deliberateOtherMod = _otherModifierHeld;
        if (SelectedHotkey == HotkeyOption.RightAlt && _lastLeftControlDownAt.HasValue)
        {
            TimeSpan delta = timestamp - _lastLeftControlDownAt.Value;
            if (delta > AltGrPairTolerance)
            {
                deliberateOtherMod = true;
            }
        }

        bool needsAltMask = SelectedHotkey is HotkeyOption.RightAlt or HotkeyOption.LeftAlt;

        if (isKeyDown)
        {
            if (IsHotkeyPhysicallyDown)
            {
                // Auto-repeat while holding key down -> swallow if recording so menu doesn't flicker
                return new KeyEventResult(HotkeyAction.None, ShouldSwallow: IsRecording, ShouldMaskAlt: false);
            }

            IsHotkeyPhysicallyDown = true;
            _abortedByChord = false;

            if (deliberateOtherMod)
            {
                _abortedByChord = true;
                return new KeyEventResult(HotkeyAction.None, ShouldSwallow: false, ShouldMaskAlt: false);
            }

            if (IsRecording)
            {
                if (SessionStartedAt.HasValue && (timestamp - SessionStartedAt.Value) < DebounceWindow)
                {
                    return new KeyEventResult(HotkeyAction.None, ShouldSwallow: true, ShouldMaskAlt: needsAltMask);
                }

                IsRecording = false;
                IsSessionActive = false;
                SessionStartedAt = null;
                return new KeyEventResult(HotkeyAction.StopRecording, ShouldSwallow: true, ShouldMaskAlt: needsAltMask);
            }

            _pressStartedAt = timestamp;
            SessionStartedAt = timestamp;
            _lastStartIssuedAt = timestamp;
            IsRecording = true;
            IsSessionActive = true;
            return new KeyEventResult(HotkeyAction.StartRecording, ShouldSwallow: true, ShouldMaskAlt: needsAltMask);
        }
        else
        {
            bool wasAborted = _abortedByChord;
            DateTimeOffset? downAt = _pressStartedAt;
            ResetPhysicalState();

            if (wasAborted || !downAt.HasValue)
            {
                return new KeyEventResult(HotkeyAction.None, ShouldSwallow: false, ShouldMaskAlt: false);
            }

            // Hold-to-talk release after >= 550ms stops & submits immediately; quick tap (<550ms) stays locked hands-free!
            if (IsRecording && (timestamp - downAt.Value) >= PushToTalkHoldThreshold)
            {
                IsRecording = false;
                IsSessionActive = false;
                SessionStartedAt = null;
                return new KeyEventResult(HotkeyAction.StopRecording, ShouldSwallow: true, ShouldMaskAlt: needsAltMask);
            }

            return new KeyEventResult(HotkeyAction.None, ShouldSwallow: needsAltMask && IsRecording, ShouldMaskAlt: needsAltMask && IsRecording);
        }
    }

    public static bool IsTriggerKey(int virtualKey, HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => virtualKey == VkRMenu,
        HotkeyOption.RightCtrl => virtualKey == VkRControl,
        HotkeyOption.LeftAlt => virtualKey == VkLMenu,
        _ => virtualKey == VkRMenu
    };

    private static bool IsAnyModifierKey(int vk) => vk is
        VkMenu or VkLMenu or VkRMenu or
        VkControl or VkLControl or VkRControl or
        VkShift or VkLShift or VkRShift or
        VkLWin or VkRWin;

    private void ResetPhysicalState()
    {
        IsHotkeyPhysicallyDown = false;
        _pressStartedAt = null;
        _abortedByChord = false;
    }
}
