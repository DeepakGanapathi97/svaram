using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Svaram.Core.Models;
using Svaram.Core.Services;

namespace Svaram.Platform.Input;

[SupportedOSPlatform("windows6.0.6000")]
public sealed class KeyboardHookThread : IHotkeyService, IDisposable
{
    private const int WhKeyboardLl = 13;
    private const uint WmQuit = 0x0012;
    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmSysKeyUp = 0x0105;
    private const uint LlkhfInjected = 0x00000010;

    private delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public nuint DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMsg
    {
        public nint Hwnd;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int PtX;
        public int PtY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SetWindowsHookExW(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetMessageW(out NativeMsg lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(in NativeMsg lpMsg);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(in NativeMsg lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessageW(uint idThread, uint msg, nuint wParam, nint lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private readonly HotkeyStateMachine _stateMachine = new();
    private readonly Lock _syncLock = new();

    private Thread? _hookThread;
    private uint _hookThreadId;
    private nint _hookHandle;
    private LowLevelKeyboardProc? _pinnedProc;
    private ManualResetEventSlim? _startupSignal;
    private volatile bool _isRunning;
    private volatile bool _isHookHealthy;

    public HotkeyOption SelectedHotkey
    {
        get => _stateMachine.SelectedHotkey;
        set
        {
            lock (_syncLock)
            {
                _stateMachine.SelectedHotkey = value;
            }
        }
    }

    public bool IsHookHealthy => _isHookHealthy;
    public Func<bool>? IsCurrentlyRecording { get; set; }
    public Func<bool>? IsSessionActive { get; set; }

    public event Action? StartRecordingRequested;
    public event Action? StopRecordingRequested;
    public event Action? CancelRecordingRequested;

    public void Start()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || _isRunning)
        {
            return;
        }

        _startupSignal?.Dispose();
        _startupSignal = new ManualResetEventSlim(false);
        _isRunning = true;

        _hookThread = new Thread(HookThreadEntry)
        {
            IsBackground = true,
            Name = "Svaram-LowLevelKeyboardHook",
            Priority = ThreadPriority.Highest
        };
        _hookThread.SetApartmentState(ApartmentState.STA);
        _hookThread.Start();
        _startupSignal.Wait(TimeSpan.FromSeconds(2));
    }

    public void Stop()
    {
        if (!_isRunning)
        {
            return;
        }

        _isRunning = false;
        _isHookHealthy = false;
        if (_hookThreadId != 0 && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            PostThreadMessageW(_hookThreadId, WmQuit, 0, 0);
        }
        _hookThread?.Join(TimeSpan.FromMilliseconds(750));
        _hookThread = null;
        _hookThreadId = 0;
    }

    private void HookThreadEntry()
    {
        _hookThreadId = GetCurrentThreadId();
        _pinnedProc = HookCallback;

        nint moduleHandle = GetModuleHandleW(null);

        _hookHandle = SetWindowsHookExW(WhKeyboardLl, _pinnedProc, moduleHandle, 0);
        _isHookHealthy = _hookHandle != 0;
        _startupSignal?.Set();

        if (!_isHookHealthy)
        {
            return;
        }

        try
        {
            while (_isRunning && GetMessageW(out NativeMsg msg, 0, 0, 0) > 0)
            {
                TranslateMessage(in msg);
                DispatchMessageW(in msg);
            }
        }
        finally
        {
            if (_hookHandle != 0)
            {
                UnhookWindowsHookEx(_hookHandle);
                _hookHandle = 0;
            }
            _pinnedProc = null;
            _isHookHealthy = false;
        }
    }

    private unsafe nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode < 0 || lParam == 0)
        {
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        uint msg = (uint)wParam;
        bool isDown = msg is WmKeyDown or WmSysKeyDown;
        bool isUp = msg is WmKeyUp or WmSysKeyUp;
        if (!isDown && !isUp)
        {
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        KbdLlHookStruct* kb = (KbdLlHookStruct*)lParam;
        int vk = (int)kb->VkCode;
        int scan = (int)kb->ScanCode;
        bool isInjected = (kb->Flags & LlkhfInjected) != 0 ||
                          kb->DwExtraInfo == (nuint)AltMask.InjectedExtraInfoMagic;

        KeyEventResult result;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        lock (_syncLock)
        {
            bool recNow = IsCurrentlyRecording?.Invoke() ?? _stateMachine.IsRecording;
            bool sessionNow = IsSessionActive?.Invoke() ?? recNow;
            _stateMachine.SyncState(recNow, sessionNow, now);
            result = _stateMachine.ProcessKeyEvent(vk, isDown, isInjected, now, scan);
        }

        if (result.ShouldMaskAlt)
        {
            AltMask.SuppressMenuBarActivation();
        }

        switch (result.Action)
        {
            case HotkeyAction.StartRecording:
                ThreadPool.QueueUserWorkItem(_ => StartRecordingRequested?.Invoke());
                break;
            case HotkeyAction.StopRecording:
                ThreadPool.QueueUserWorkItem(_ => StopRecordingRequested?.Invoke());
                break;
            case HotkeyAction.CancelRecording:
                ThreadPool.QueueUserWorkItem(_ => CancelRecordingRequested?.Invoke());
                break;
        }

        return result.ShouldSwallow ? 1 : CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        Stop();
        _startupSignal?.Dispose();
        GC.SuppressFinalize(this);
    }
}
