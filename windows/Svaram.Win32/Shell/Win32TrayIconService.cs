using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Svaram.Core.Models;
using Svaram.Core.Services;

namespace Svaram.Win32.Shell;

/// <summary>
/// Native Win32 system tray service loading Svaram.ico cleanly, recovering across explorer restarts
/// (TaskbarCreated), and providing quick mode switching + floating pill controls in the popup menu.
/// </summary>
public sealed class Win32TrayIconService : IDisposable
{
    private const uint WmApp = 0x8000;
    private const uint WmTrayCallback = WmApp + 1;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmRButtonUp = 0x0205;
    private const uint NifMessage = 0x01;
    private const uint NifIcon = 0x02;
    private const uint NifTip = 0x04;
    private const uint NimAdd = 0x00;
    private const uint NimModify = 0x01;
    private const uint NimDelete = 0x02;
    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint LrDefaultSize = 0x0040;
    private const uint MfString = 0x0000;
    private const uint MfSeparator = 0x0800;
    private const uint MfChecked = 0x0008;
    private const uint MfPopup = 0x0010;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCmd = 0x0100;

    private const uint CmdOpenHub = 1001;
    private const uint CmdStartStop = 1002;
    private const uint CmdTogglePill = 1003;
    private const uint CmdPreviewPill = 1004;
    private const uint CmdExit = 1099;
    private const uint CmdModeBase = 2000;

    private readonly AppState _appState;
    private readonly uint _taskbarCreatedMsg;
    private readonly WndProcDelegate _wndProc;
    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _iconAdded;

    public event Action? OpenRequested;
    public event Action? ExitRequested;

    public Win32TrayIconService(AppState appState, string? icoPath = null)
    {
        _appState = appState;
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        _wndProc = WindowProc;

        CreateHiddenWindow();
        LoadTrayIcon(icoPath);
        AddIconToShell();
        _appState.PropertyChanged += OnAppStateChanged;
    }

    private void OnAppStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectedMode) or nameof(AppState.SelectedHotkey))
        {
            if (_iconAdded && _hwnd != IntPtr.Zero)
            {
                NOTIFYICONDATAW data = CreateNotifyData();
                _ = Shell_NotifyIconW(NimModify, ref data);
            }
        }
    }

    private void CreateHiddenWindow()
    {
        string clsName = $"SvaramTrayMsgWindow_{Guid.NewGuid():N}";
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandle(null),
            lpszClassName = clsName
        };
        _ = RegisterClassExW(ref wc);
        _hwnd = CreateWindowExW(0, clsName, "SvaramTrayHost", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
    }

    private void LoadTrayIcon(string? explicitPath)
    {
        string candidate = explicitPath ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Svaram.ico");
        if (File.Exists(candidate))
        {
            _hIcon = LoadImageW(IntPtr.Zero, candidate, ImageIcon, 32, 32, LrLoadFromFile | LrDefaultSize);
        }
        if (_hIcon == IntPtr.Zero)
        {
            _hIcon = LoadIcon(IntPtr.Zero, (IntPtr)32512);
        }
    }

    private void AddIconToShell()
    {
        if (_hwnd == IntPtr.Zero) return;
        NOTIFYICONDATAW data = CreateNotifyData();
        _iconAdded = Shell_NotifyIconW(NimAdd, ref data);
    }

    private NOTIFYICONDATAW CreateNotifyData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NifMessage | NifIcon | NifTip,
        uCallbackMessage = WmTrayCallback,
        hIcon = _hIcon,
        szTip = $"Svaram ({_appState.SelectedMode.Title()})"
    };

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == _taskbarCreatedMsg && _taskbarCreatedMsg != 0)
        {
            AddIconToShell();
            return IntPtr.Zero;
        }

        if (msg == WmTrayCallback)
        {
            uint mouseEvent = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseEvent == WmLButtonUp)
            {
                OpenRequested?.Invoke();
            }
            else if (mouseEvent == WmRButtonUp)
            {
                ShowPopupMenu();
            }
            return IntPtr.Zero;
        }

        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowPopupMenu()
    {
        IntPtr menu = CreatePopupMenu();
        IntPtr modesMenu = CreatePopupMenu();
        if (menu == IntPtr.Zero || modesMenu == IntPtr.Zero) return;

        try
        {
            IReadOnlyList<OutputMode> modes = OutputModeExtensions.All;
            for (int i = 0; i < modes.Count; i++)
            {
                uint flags = MfString | (_appState.SelectedMode == modes[i] ? MfChecked : 0);
                AppendMenuW(modesMenu, flags, (UIntPtr)(CmdModeBase + i), modes[i].Title());
            }

            AppendMenuW(menu, MfString, (UIntPtr)CmdStartStop,
                _appState.AudioService.IsRecording ? "Finish & Paste Dictation" : $"Start Dictation ({_appState.SelectedHotkey.PillBadge()})");
            AppendMenuW(menu, MfString, (UIntPtr)CmdPreviewPill, "Preview Floating Pill (5s)");
            AppendMenuW(menu, MfString, (UIntPtr)CmdOpenHub, "Open Svaram Studio");
            AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);
            AppendMenuW(menu, MfPopup, (UIntPtr)(ulong)modesMenu, $"Output Mode ({_appState.SelectedMode.ShortLabel()})");
            AppendMenuW(menu, MfString | (_appState.ShowFloatingPill ? MfChecked : 0), (UIntPtr)CmdTogglePill, "Show Floating Status Pill");
            AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);
            AppendMenuW(menu, MfString, (UIntPtr)CmdExit, "Quit Svaram");

            GetCursorPos(out POINT pt);
            SetForegroundWindow(_hwnd);
            uint selectedCmd = TrackPopupMenuEx(menu, TpmRightButton | TpmReturnCmd, pt.x, pt.y, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, 0x0000, IntPtr.Zero, IntPtr.Zero);

            if (selectedCmd == CmdOpenHub)
            {
                OpenRequested?.Invoke();
            }
            else if (selectedCmd == CmdPreviewPill)
            {
                _appState.PreviewFloatingPill(5.0);
            }
            else if (selectedCmd == CmdStartStop)
            {
                _appState.ToggleVoiceSessionFromUi();
            }
            else if (selectedCmd == CmdTogglePill)
            {
                _appState.ShowFloatingPill = !_appState.ShowFloatingPill;
            }
            else if (selectedCmd == CmdExit)
            {
                ExitRequested?.Invoke();
            }
            else if (selectedCmd >= CmdModeBase && selectedCmd < CmdModeBase + (uint)modes.Count)
            {
                _appState.SelectedMode = modes[(int)(selectedCmd - CmdModeBase)];
            }
        }
        finally
        {
            DestroyMenu(modesMenu);
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        _appState.PropertyChanged -= OnAppStateChanged;
        if (_iconAdded && _hwnd != IntPtr.Zero)
        {
            NOTIFYICONDATAW data = CreateNotifyData();
            _ = Shell_NotifyIconW(NimDelete, ref data);
            _iconAdded = false;
        }
        if (_hwnd != IntPtr.Zero)
        {
            _ = DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
        if (_hIcon != IntPtr.Zero)
        {
            _ = DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? lpModuleName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string lpString);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr hInstance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadImageW(IntPtr hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);
    [DllImport("user32.dll")] private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr hMenu);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
