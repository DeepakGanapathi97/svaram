// Windows/src/Svaram.Platform/Input/HotkeyStateMachine.cs
// Pure state machine for hotkey processing, toggle logic, debounce, and escape handling

using System;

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
    bool ShouldMaskAlt
);

public sealed class HotkeyStateMachine
{
    // Windows Virtual Key codes
    public const int VK_ESCAPE = 0x1B;
    public const int VK_MENU = 0x12;       // Alt
    public const int VK_LMENU = 0xA4;      // Left Alt
    public const int VK_RMENU = 0xA5;      // Right Alt
    public const int VK_CONTROL = 0x11;
    public const int VK_LCONTROL = 0xA2;
    public const int VK_RCONTROL = 0xA3;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;
    public const int VK_TAB = 0x09;

    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;

    public bool IsRecording { get; private set; }
    public bool IsHotkeyPhysicallyDown { get; private set; }
    public DateTimeOffset? SessionStartedAt { get; private set; }

    public void SetRecordingState(bool recording)
    {
        IsRecording = recording;
        if (!recording)
        {
            SessionStartedAt = null;
        }
    }

    public KeyEventResult ProcessKeyEvent(
        int virtualKey,
        bool isKeyDown,
        bool isInjected,
        DateTimeOffset timestamp)
    {
        // Rule: Always ignore injected events so Svaram's own SendInput never triggers or cancels
        if (isInjected)
        {
            return new KeyEventResult(HotkeyAction.None, false, false);
        }

        // Rule: Esc swallows and cancels ONLY while actively recording (BUG-01 parity)
        if (virtualKey == VK_ESCAPE)
        {
            if (IsRecording && isKeyDown)
            {
                IsHotkeyPhysicallyDown = false;
                SessionStartedAt = null;
                IsRecording = false;
                return new KeyEventResult(HotkeyAction.CancelRecording, ShouldSwallow: true, ShouldMaskAlt: false);
            }
            return new KeyEventResult(HotkeyAction.None, ShouldSwallow: false, ShouldMaskAlt: false);
        }

        // Check if the current key matches our trigger hotkey
        bool isTriggerKey = IsTriggerKey(virtualKey, SelectedHotkey);

        if (isTriggerKey)
        {
            if (isKeyDown)
            {
                if (!IsHotkeyPhysicallyDown)
                {
                    IsHotkeyPhysicallyDown = true;

                    if (IsRecording)
                    {
                        // 0.25 s debounce guard against accidental switch flutter
                        if (SessionStartedAt.HasValue && (timestamp - SessionStartedAt.Value).TotalSeconds < 0.25)
                        {
                            return new KeyEventResult(HotkeyAction.None, false, false);
                        }

                        SessionStartedAt = null;
                        IsRecording = false;
                        return new KeyEventResult(HotkeyAction.StopRecording, false, ShouldMaskAlt: IsAltHotkey(SelectedHotkey));
                    }
                    else
                    {
                        // Press-to-toggle hands-free recording
                        SessionStartedAt = timestamp;
                        IsRecording = true;
                        return new KeyEventResult(HotkeyAction.StartRecording, false, false);
                    }
                }
                return new KeyEventResult(HotkeyAction.None, false, false);
            }
            else // KeyUp
            {
                bool wasDown = IsHotkeyPhysicallyDown;
                IsHotkeyPhysicallyDown = false;
                bool maskAlt = wasDown && IsAltHotkey(SelectedHotkey);
                return new KeyEventResult(HotkeyAction.None, false, ShouldMaskAlt: maskAlt);
            }
        }

        // If trigger key is held down and another key is pressed within 0.8 s (e.g. Alt+Tab, Alt+F4, Alt+Letters),
        // cancel so standard system and app shortcuts are never intercepted
        if (IsHotkeyPhysicallyDown && isKeyDown)
        {
            double heldSoFarSec = SessionStartedAt.HasValue
                ? (timestamp - SessionStartedAt.Value).TotalSeconds
                : 0.0;

            if (heldSoFarSec < 0.8)
            {
                IsHotkeyPhysicallyDown = false;
                SessionStartedAt = null;
                bool wasRecording = IsRecording;
                IsRecording = false;

                if (wasRecording)
                {
                    return new KeyEventResult(HotkeyAction.CancelRecording, false, false);
                }
            }
        }

        return new KeyEventResult(HotkeyAction.None, false, false);
    }

    private static bool IsTriggerKey(int vk, HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => vk is VK_RMENU or VK_MENU,
        HotkeyOption.RightCtrl => vk is VK_RCONTROL or VK_CONTROL,
        HotkeyOption.LeftAltWin => vk is VK_LMENU or VK_LWIN,
        _ => false
    };

    private static bool IsAltHotkey(HotkeyOption option) =>
        option is HotkeyOption.RightAlt or HotkeyOption.LeftAltWin;

    public static bool IsAltGrKeyboardLayout(IntPtr hkl)
    {
        // 0x00000439 = Hindi (Devanagari InScript)
        // 0x0000040C = French, 0x00000407 = German, 0x00000415 = Polish
        long langId = (long)hkl & 0xFFFF;
        return langId switch
        {
            0x0439 or 0x040C or 0x0407 or 0x0415 or 0x0408 or 0x0410 or 0x0416 => true,
            _ => false
        };
    }
}
