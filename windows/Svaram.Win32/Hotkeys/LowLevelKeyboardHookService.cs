using System;
using System.Runtime.InteropServices;
using System.Threading;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Storage;

namespace Svaram.Win32.Hotkeys;

/// <summary>
/// Dedicated Win32 message-pump thread hosting WH_KEYBOARD_LL so hook callbacks execute in microseconds
/// without stalling on COM UI Automation or triggering Windows hook timeout eviction.
/// </summary>
public sealed class LowLevelKeyboardHookService : IGlobalHotkeyService
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmQuit = 0x0012;
    private const uint LlkHfExtended = 0x01;
    private const uint LlkHfInjected = 0x10;
    private const ushort VkNoNameMask = 0x07;

    private readonly HotkeyStateMachine _fsm = new();
    private readonly SynchronizationContext? _uiSyncContext;

    private Thread? _hookThread;
    private uint _hookThreadId;
    private IntPtr _hookHandle;
    private LowLevelKeyboardProc? _hookDelegate;

    public HotkeyOption SelectedHotkey
    {
        get => _fsm.SelectedHotkey;
        set
        {
            _fsm.SelectedHotkey = value;
            _fsm.Reset();
        }
    }

    public bool IsHookActive { get; private set; }
    public string LastHookError { get; private set; } = "";

    public Func<bool>? IsCurrentlyRecording { get; set; }
    public Func<bool>? IsSessionActive { get; set; }

    public event Action? StartRecordingRequested;
    public event Action? StopRecordingRequested;
    public event Action? CancelRecordingRequested;
    public event Action<bool>? HookStatusChanged;

    public LowLevelKeyboardHookService(SynchronizationContext? uiSyncContext = null)
    {
        _uiSyncContext = uiSyncContext ?? SynchronizationContext.Current;
    }

    public void Start()
    {
        if (_hookThread != null) return;

        using var readyEvent = new ManualResetEventSlim(false);
        _hookThread = new Thread(() => RunMessageLoop(readyEvent))
        {
            IsBackground = true,
            Name = "Svaram.LowLevelKeyboardHook"
        };
        _hookThread.SetApartmentState(ApartmentState.STA);
        _hookThread.Start();
        readyEvent.Wait(TimeSpan.FromSeconds(2));
    }

    public void Stop()
    {
        uint tid = _hookThreadId;
        if (tid != 0)
        {
            _ = PostThreadMessage(tid, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }
        _hookThread?.Join(TimeSpan.FromSeconds(1));
        _hookThread = null;
        _hookThreadId = 0;
        IsHookActive = false;
        HookStatusChanged?.Invoke(false);
    }

    public void RestartHook()
    {
        Stop();
        _fsm.Reset();
        Start();
    }

    private void RunMessageLoop(ManualResetEventSlim readyEvent)
    {
        _hookThreadId = GetCurrentThreadId();
        _hookDelegate = HookCallback;
        IntPtr hMod = GetModuleHandle(null);
        _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookDelegate, hMod, 0);

        if (_hookHandle == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            LastHookError = $"SetWindowsHookEx failed (Win32 error {err})";
            IsHookActive = false;
            AppLogger.Error("HotkeyHook", LastHookError);
            HookStatusChanged?.Invoke(false);
            readyEvent.Set();
            return;
        }

        LastHookError = "";
        IsHookActive = true;
        HookStatusChanged?.Invoke(true);
        readyEvent.Set();

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        IsHookActive = false;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                KbdLlHookStruct info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                int msg = wParam.ToInt32();
                bool isKeyDown = msg is WmKeyDown or WmSysKeyDown;
                bool isKeyUp = msg is WmKeyUp or WmSysKeyUp;

                if (isKeyDown || isKeyUp)
                {
                    bool isExtended = (info.Flags & LlkHfExtended) != 0;
                    bool isInjected = (info.Flags & LlkHfInjected) != 0;
                    bool isRecording = IsCurrentlyRecording?.Invoke() ?? false;
                    bool isSessionActive = IsSessionActive?.Invoke() ?? isRecording;

                    HotkeyAction action = _fsm.ProcessKeyEvent(
                        (int)info.VkCode,
                        isKeyDown,
                        isExtended,
                        isInjected,
                        isRecording,
                        isSessionActive,
                        DateTimeOffset.UtcNow);

                    switch (action)
                    {
                        case HotkeyAction.StartRecording:
                            SendAltMenuMaskIfNeeded();
                            Dispatch(() => StartRecordingRequested?.Invoke());
                            break;
                        case HotkeyAction.StopRecording:
                            SendAltMenuMaskIfNeeded();
                            Dispatch(() => StopRecordingRequested?.Invoke());
                            break;
                        case HotkeyAction.CancelRecording:
                            Dispatch(() => CancelRecordingRequested?.Invoke());
                            break;
                        case HotkeyAction.RequestAltMenuMask:
                            SendAltMenuMaskIfNeeded();
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("HotkeyHook", $"Callback error: {ex.Message}");
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void SendAltMenuMaskIfNeeded()
    {
        if (SelectedHotkey is not (HotkeyOption.RightAlt or HotkeyOption.LeftAlt)) return;

        INPUT[] inputs =
        [
            new INPUT
            {
                type = 1,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VkNoNameMask, dwFlags = 0 }
                }
            },
            new INPUT
            {
                type = 1,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VkNoNameMask, dwFlags = 0x0002 }
                }
            }
        ];
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private void Dispatch(Action action)
    {
        if (_uiSyncContext != null)
        {
            _uiSyncContext.Post(_ => action(), null);
        }
        else
        {
            action();
        }
    }

    public void Dispose() => Stop();

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
