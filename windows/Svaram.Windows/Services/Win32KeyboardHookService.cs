using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

/// <summary>
/// Global low-level keyboard hook service with Alt-Menu-Masking (WindowsShortcutMaskingV2)
/// reverse-engineered from Wispr Flow Windows Helper.
/// Handles Push-to-Talk (held >= 280ms), Hands-Free Locked Mode (tap < 280ms),
/// and Escape cancellation without focus stealing or activating the Windows menu bar.
/// </summary>
public sealed class Win32KeyboardHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int VK_ESCAPE = 0x1B;
    private const int VK_SPACE = 0x20;
    private const int VK_LMENU = 0xA4;    // Left Alt
    private const int VK_RMENU = 0xA5;    // Right Alt
    private const int VK_RCONTROL = 0xA3; // Right Ctrl
    private const int VK_CONTROL = 0x11;
    private const int VK_NONAME = 0x07;   // Neutral key code for Alt-masking

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    private IntPtr _hookId = IntPtr.Zero;
    private readonly LowLevelKeyboardProc _proc;
    private bool _isTriggerKeyDown;
    private bool _otherKeyPressedDuringHold;
    private DateTime _keyDownTimestamp = DateTime.MinValue;
    private bool _stopOnRelease;

    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
    public Func<bool>? IsCurrentlyRecording { get; set; }
    public Func<bool>? IsCurrentlyLocked { get; set; }

    public event Action? OnStartPushToTalk;
    public event Action? OnPromoteToLockedMode;
    public event Action? OnStopRecording;
    public event Action? OnCancelRecording;

    public Win32KeyboardHookService()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;
        try
        {
            IntPtr moduleHandle = IntPtr.Zero;
            try
            {
                using var curProcess = Process.GetCurrentProcess();
                using var curModule = curProcess.MainModule;
                moduleHandle = GetModuleHandle(curModule?.ModuleName);
            }
            catch { }

            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);
            if (_hookId == IntPtr.Zero)
            {
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
            }
        }
        catch { }
    }

    public void Stop()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isKeyDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
                bool isKeyUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);
                var hookStruct = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)hookStruct.vkCode;

                // Ignore synthetic events injected by our own SendInput (LLKHF_INJECTED = 0x10)
                if ((hookStruct.flags & 0x10) != 0)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // Escape always cancels recording immediately
                if (isKeyDown && vk == VK_ESCAPE && (IsCurrentlyRecording?.Invoke() ?? false))
                {
                    _isTriggerKeyDown = false;
                    _stopOnRelease = false;
                    OnCancelRecording?.Invoke();
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                if (MatchesSelectedHotkey(vk, hookStruct.flags))
                {
                    if (isKeyDown && !_isTriggerKeyDown)
                    {
                        _isTriggerKeyDown = true;
                        _otherKeyPressedDuringHold = false;
                        _keyDownTimestamp = DateTime.UtcNow;

                        bool currentlyRec = IsCurrentlyRecording?.Invoke() ?? false;
                        bool currentlyLocked = IsCurrentlyLocked?.Invoke() ?? false;

                        if (currentlyLocked)
                        {
                            // Tapping while locked stops and commits dictation
                            _stopOnRelease = false;
                            _isTriggerKeyDown = false;
                            SendAltMenuMaskIfNeeded();
                            OnStopRecording?.Invoke();
                            return (IntPtr)1; // Block default menu activation
                        }
                        else if (currentlyRec)
                        {
                            _stopOnRelease = true;
                        }
                        else
                        {
                            _stopOnRelease = false;
                            OnStartPushToTalk?.Invoke();
                        }

                        // Block default menu bar keydown for Alt keys
                        if (SelectedHotkey == HotkeyOption.RightAlt || SelectedHotkey == HotkeyOption.LeftAlt)
                        {
                            return (IntPtr)1;
                        }
                    }
                    else if (isKeyUp && _isTriggerKeyDown)
                    {
                        _isTriggerKeyDown = false;
                        double heldMs = (DateTime.UtcNow - _keyDownTimestamp).TotalMilliseconds;

                        SendAltMenuMaskIfNeeded();

                        bool currentlyRec = IsCurrentlyRecording?.Invoke() ?? false;
                        if (!currentlyRec)
                        {
                            return (IntPtr)1;
                        }

                        if (_otherKeyPressedDuringHold)
                        {
                            OnCancelRecording?.Invoke();
                            return (IntPtr)1;
                        }

                        if (_stopOnRelease)
                        {
                            _stopOnRelease = false;
                            OnStopRecording?.Invoke();
                            return (IntPtr)1;
                        }

                        // Dual-mode transition:
                        // Held >= 280ms -> Push-to-Talk (commits on release)
                        // Tap < 280ms   -> Hands-Free Locked Mode (keeps recording)
                        if (heldMs >= 280)
                        {
                            OnStopRecording?.Invoke();
                        }
                        else
                        {
                            OnPromoteToLockedMode?.Invoke();
                        }

                        return (IntPtr)1;
                    }
                }
                else if (isKeyDown && _isTriggerKeyDown)
                {
                    // User pressed another key during hold (e.g. Alt+Tab, Alt+F4)
                    _otherKeyPressedDuringHold = true;
                    if (IsCurrentlyRecording?.Invoke() ?? false)
                    {
                        OnCancelRecording?.Invoke();
                    }
                }
            }
        }
        catch { }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void SendAltMenuMaskIfNeeded()
    {
        if (SelectedHotkey != HotkeyOption.RightAlt && SelectedHotkey != HotkeyOption.LeftAlt) return;

        // Discovered in Wispr Flow Helper: WindowsShortcutMaskingV2
        // Synthesizes a neutral VK_NONAME (0x07) keystroke to satisfy Windows keyboard state
        // and prevent the active window from focusing its menu bar (File/Edit/View).
        try
        {
            var inputs = new INPUT[2];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].U.ki.wVk = VK_NONAME;
            inputs[0].U.ki.dwFlags = 0;

            inputs[1].type = INPUT_KEYBOARD;
            inputs[1].U.ki.wVk = VK_NONAME;
            inputs[1].U.ki.dwFlags = KEYEVENTF_KEYUP;

            SendInput(2, inputs, Marshal.SizeOf<INPUT>());
        }
        catch { }
    }

    private bool MatchesSelectedHotkey(int vk, uint flags) => SelectedHotkey switch
    {
        HotkeyOption.RightAlt => vk == VK_RMENU || (vk == 0x12 && (flags & 1) != 0),
        HotkeyOption.LeftAlt => vk == VK_LMENU || (vk == 0x12 && (flags & 1) == 0),
        HotkeyOption.RightCtrl => vk == VK_RCONTROL || (vk == 0x11 && (flags & 1) != 0),
        HotkeyOption.CtrlSpace => vk == VK_SPACE && (GetKeyState(VK_CONTROL) & 0x8000) != 0,
        _ => vk == VK_RMENU
    };

    public void Dispose() => Stop();
}
