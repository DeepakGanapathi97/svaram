using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

/// <summary>
/// Global low-level keyboard hook service modeled on Wispr Flow's
/// WisprFlowHelper.Keyboard.KeyboardService (ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5).
/// Uses SetWindowsHookEx(WH_KEYBOARD_LL) to detect Push-to-Talk hold, double-tap hands-free lock,
/// and Escape cancellation without stealing focus from the foreground application.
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

    private IntPtr _hookId = IntPtr.Zero;
    private readonly LowLevelKeyboardProc _proc;
    private bool _isTriggerKeyDown;
    private bool _otherKeyPressedDuringHold;
    private DateTime _lastTapTime = DateTime.MinValue;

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
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        var moduleHandle = GetModuleHandle(curModule?.ModuleName);
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);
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

            if (isKeyDown && vk == VK_ESCAPE && (IsCurrentlyRecording?.Invoke() ?? false))
            {
                _isTriggerKeyDown = false;
                OnCancelRecording?.Invoke();
                return CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            if (MatchesSelectedHotkey(vk))
            {
                if (isKeyDown && !_isTriggerKeyDown)
                {
                    _isTriggerKeyDown = true;
                    _otherKeyPressedDuringHold = false;

                    var now = DateTime.UtcNow;
                    bool isDoubleTap = (now - _lastTapTime).TotalMilliseconds <= 340;
                    _lastTapTime = now;

                    if (IsCurrentlyLocked?.Invoke() ?? false)
                    {
                        OnStopRecording?.Invoke();
                    }
                    else if (isDoubleTap && (IsCurrentlyRecording?.Invoke() ?? false))
                    {
                        OnPromoteToLockedMode?.Invoke();
                    }
                    else if (!(IsCurrentlyRecording?.Invoke() ?? false))
                    {
                        OnStartPushToTalk?.Invoke();
                    }
                }
                else if (isKeyUp && _isTriggerKeyDown)
                {
                    _isTriggerKeyDown = false;
                    if (!(IsCurrentlyLocked?.Invoke() ?? false) && (IsCurrentlyRecording?.Invoke() ?? false))
                    {
                        if (_otherKeyPressedDuringHold)
                        {
                            OnCancelRecording?.Invoke();
                        }
                        else
                        {
                            OnStopRecording?.Invoke();
                        }
                    }
                }
            }
            else if (isKeyDown && _isTriggerKeyDown)
            {
                // User pressed another key in combination (e.g. Alt+Tab), cancel dictation
                _otherKeyPressedDuringHold = true;
                if (IsCurrentlyRecording?.Invoke() ?? false)
                {
                    OnCancelRecording?.Invoke();
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private bool MatchesSelectedHotkey(int vk) => SelectedHotkey switch
    {
        HotkeyOption.RightAlt => vk == VK_RMENU,
        HotkeyOption.LeftAlt => vk == VK_LMENU,
        HotkeyOption.RightCtrl => vk == VK_RCONTROL,
        HotkeyOption.CtrlSpace => vk == VK_SPACE && (GetKeyState(VK_CONTROL) & 0x8000) != 0,
        _ => vk == VK_RMENU
    };

    public void Dispose() => Stop();
}
