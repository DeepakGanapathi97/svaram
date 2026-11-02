// Windows/src/Svaram.Platform/Input/KeyboardHookThread.cs
// Dedicated background thread running a Win32 message loop with a low-level keyboard hook (WH_KEYBOARD_LL)

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Channels;

namespace Svaram.Platform.Input;

public sealed class KeyboardHookThread : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_INJECTED = 0x00000010;

    private readonly HotkeyStateMachine _stateMachine;
    private readonly Channel<HotkeyAction> _actionChannel;
    private Thread? _hookThread;
    private IntPtr _hookHandle = IntPtr.Zero;
    private uint _hookThreadId;
    private LowLevelKeyboardProc? _proc;
    private bool _isDisposed;
    private Timer? _healthCheckTimer;

    public ChannelReader<HotkeyAction> ActionReader => _actionChannel.Reader;
    public HotkeyStateMachine StateMachine => _stateMachine;

    public KeyboardHookThread(HotkeyStateMachine? stateMachine = null)
    {
        _stateMachine = stateMachine ?? new HotkeyStateMachine();
        _actionChannel = Channel.CreateUnbounded<HotkeyAction>(new UnboundedChannelOptions
        {
            SingleWriter = true,
            SingleReader = false
        });
    }

    public void Start()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        _hookThread = new Thread(RunHookLoop)
        {
            Name = "Svaram.KeyboardHookThread",
            IsBackground = true
        };
        _hookThread.SetApartmentState(ApartmentState.STA);
        _hookThread.Start();

        // 10-second periodic hook health check
        _healthCheckTimer = new Timer(CheckHookHealth, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    private void RunHookLoop()
    {
        _hookThreadId = GetCurrentThreadId();
        _proc = HookCallback;

        using var process = System.Diagnostics.Process.GetCurrentProcess();
        using var module = process.MainModule;
        IntPtr hMod = module != null ? GetModuleHandle(module.ModuleName) : IntPtr.Zero;

        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);

        // Win32 Message Loop
        while (!_isDisposed && GetMessage(out var msg, IntPtr.Zero, 0, 0))
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            bool isKeyDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            bool isKeyUp = msg is WM_KEYUP or WM_SYSKEYUP;

            if (isKeyDown || isKeyUp)
            {
                var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                bool isInjected = (kbd.flags & LLKHF_INJECTED) != 0;

                var result = _stateMachine.ProcessKeyEvent(
                    (int)kbd.vkCode,
                    isKeyDown,
                    isInjected,
                    DateTimeOffset.UtcNow
                );

                if (result.ShouldMaskAlt)
                {
                    AltMask.SuppressMenuBarActivation();
                }

                if (result.Action != HotkeyAction.None)
                {
                    _actionChannel.Writer.TryWrite(result.Action);
                }

                if (result.ShouldSwallow)
                {
                    return (IntPtr)1; // Consume key, do not forward to focused window
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void CheckHookHealth(object? state)
    {
        if (_isDisposed || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        // If hook handle is zero or invalid, restart hook loop
        if (_hookHandle == IntPtr.Zero && _hookThread != null && !_hookThread.IsAlive)
        {
            Start();
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _healthCheckTimer?.Dispose();
        _actionChannel.Writer.TryComplete();

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && _hookThreadId != 0)
        {
            PostThreadMessage(_hookThreadId, 0x0012 /* WM_QUIT */, UIntPtr.Zero, IntPtr.Zero);
        }

        if (_hookThread != null && _hookThread.IsAlive)
        {
            _hookThread.Join(500);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int pt_x;
        public int pt_y;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);
}
