using System.Runtime.InteropServices;
using Svaram.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

/// <summary>Hosts a Win32 system-tray notification icon with context menu actions for Svaram.</summary>
public sealed unsafe class TrayIcon : IDisposable
{
    private const uint CallbackMessageId = PInvoke.WM_USER + 101;
    private const uint TrayIconId = 1;
    private const nuint MenuOpenHub = 1001;
    private const nuint MenuToggleDictation = 1002;
    private const nuint MenuOpenSetup = 1003;
    private const nuint MenuQuit = 1004;
    private const nuint MenuPreviewPill = 1005;
    private const nuint MenuToggleFloatingPill = 1006;

    /// <summary>First command id reserved for the output-style submenu.</summary>
    internal const nuint ModeCommandBase = 2000;

    [ThreadStatic]
    private static TrayIcon? t_activeThreadInstance;

    private readonly string _tooltip;
    private readonly string? _iconFilePath;
    private readonly Action _onOpenHub;
    private readonly Action _onToggleDictation;
    private readonly Action _onOpenSetup;
    private readonly Action _onQuit;
    private readonly Action? _onPreviewPill;
    private readonly Action? _onToggleFloatingPill;
    private readonly Func<OutputMode>? _getSelectedMode;
    private readonly Action<OutputMode>? _onSelectMode;
    private readonly Func<bool>? _getFloatingPillVisible;
    private readonly Action<Action>? _uiDispatcher;
    private readonly ManualResetEventSlim _readySignal = new(false);

    private Thread? _thread;
    private uint _nativeThreadId;
    private nint _hwnd;
    private nint _ownedIcon;
    private bool _iconAdded;
    private bool _started;
    private bool _disposed;
    private WNDPROC? _wndProcDelegate;

    /// <summary>Initializes a Win32 tray icon controller with UI action callbacks.</summary>
    public TrayIcon(
        Action onOpenHub,
        Action onToggleDictation,
        Action onOpenSetup,
        Action onQuit,
        Action? onPreviewPill = null,
        Action? onToggleFloatingPill = null,
        Func<OutputMode>? getSelectedMode = null,
        Action<OutputMode>? onSelectMode = null,
        Func<bool>? getFloatingPillVisible = null,
        string tooltip = "Svaram",
        string? iconFilePath = null,
        Action<Action>? uiDispatcher = null)
    {
        _onOpenHub = onOpenHub ?? throw new ArgumentNullException(nameof(onOpenHub));
        _onToggleDictation = onToggleDictation ?? throw new ArgumentNullException(nameof(onToggleDictation));
        _onOpenSetup = onOpenSetup ?? throw new ArgumentNullException(nameof(onOpenSetup));
        _onQuit = onQuit ?? throw new ArgumentNullException(nameof(onQuit));
        _onPreviewPill = onPreviewPill;
        _onToggleFloatingPill = onToggleFloatingPill;
        _getSelectedMode = getSelectedMode;
        _onSelectMode = onSelectMode;
        _getFloatingPillVisible = getFloatingPillVisible;
        _tooltip = string.IsNullOrWhiteSpace(tooltip) ? "Svaram" : tooltip.Trim();
        _iconFilePath = iconFilePath;
        _uiDispatcher = uiDispatcher;
    }

    /// <summary>Starts the tray message loop thread and registers the notification icon.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            return;
        }

        _started = true;
        _thread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "Svaram.TrayIcon",
        };
        _thread.Start();
        _readySignal.Wait();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        uint tid = Volatile.Read(ref _nativeThreadId);
        if (tid != 0)
        {
            _ = PInvoke.PostThreadMessage(tid, PInvoke.WM_QUIT, default, default);
        }

        if (_thread is not null && Environment.CurrentManagedThreadId != _thread.ManagedThreadId)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _readySignal.Dispose();
    }

    private void RunMessageLoop()
    {
        Volatile.Write(ref _nativeThreadId, PInvoke.GetCurrentThreadId());
        t_activeThreadInstance = this;
        string className = $"SvaramTrayMsgWindow_{Guid.NewGuid():N}";
        HMODULE module = PInvoke.GetModuleHandle(default(PCWSTR));
        HINSTANCE hInstance = new((void*)module.Value);
        _wndProcDelegate = WndProc;

        try
        {
            fixed (char* classNamePtr = className)
            {
                WNDCLASSEXW wndClass = new()
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                    lpfnWndProc = _wndProcDelegate,
                    hInstance = hInstance,
                    lpszClassName = new PCWSTR(classNamePtr),
                };

                _ = PInvoke.RegisterClassEx(in wndClass);
                HWND hwnd = PInvoke.CreateWindowEx(
                    default,
                    new PCWSTR(classNamePtr),
                    new PCWSTR(classNamePtr),
                    default,
                    0,
                    0,
                    0,
                    0,
                    new HWND((void*)-3), // HWND_MESSAGE
                    default,
                    hInstance,
                    null);

                _hwnd = (nint)hwnd.Value;
                if (_hwnd != 0)
                {
                    AddTrayIcon(hwnd);
                }

                _readySignal.Set();

                if (_hwnd != 0)
                {
                    MSG msg;
                    while (PInvoke.GetMessage(out msg, default, 0, 0) > 0)
                    {
                        _ = PInvoke.TranslateMessage(in msg);
                        _ = PInvoke.DispatchMessage(in msg);
                    }

                    RemoveTrayIcon(hwnd);
                    _ = PInvoke.DestroyWindow(hwnd);
                }

                _ = PInvoke.UnregisterClass(new PCWSTR(classNamePtr), hInstance);
            }
        }
        finally
        {
            if (_ownedIcon != 0)
            {
                _ = PInvoke.DestroyIcon(new HICON((void*)_ownedIcon));
                _ownedIcon = 0;
            }

            t_activeThreadInstance = null;
        }
    }

    private void AddTrayIcon(HWND hwnd)
    {
        HICON hIcon = default;
        if (!string.IsNullOrWhiteSpace(_iconFilePath) && File.Exists(_iconFilePath))
        {
            fixed (char* pathPtr = _iconFilePath)
            {
                HANDLE loaded = PInvoke.LoadImage(
                    default,
                    new PCWSTR(pathPtr),
                    GDI_IMAGE_TYPE.IMAGE_ICON,
                    32,
                    32,
                    IMAGE_FLAGS.LR_LOADFROMFILE);
                if (!loaded.IsNull)
                {
                    _ownedIcon = (nint)loaded.Value;
                    hIcon = new HICON(loaded.Value);
                }
            }
        }

        if (hIcon.IsNull)
        {
            hIcon = PInvoke.LoadIcon(default(HINSTANCE), PInvoke.IDI_APPLICATION);
        }

        NOTIFYICONDATAW nid = new()
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = hwnd,
            uID = TrayIconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP,
            uCallbackMessage = CallbackMessageId,
            hIcon = hIcon,
        };

        ReadOnlySpan<char> tip = _tooltip.Length > 127 ? _tooltip.AsSpan(0, 127) : _tooltip.AsSpan();
        tip.CopyTo(new Span<char>(nid.szTip.Value, 128));

        _iconAdded = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, in nid);
    }

    private void RemoveTrayIcon(HWND hwnd)
    {
        if (!_iconAdded)
        {
            return;
        }

        NOTIFYICONDATAW nid = new()
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = hwnd,
            uID = TrayIconId,
        };
        _ = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, in nid);
        _iconAdded = false;
    }

    private void ShowContextMenu(HWND hwnd)
    {
        HMENU menu = PInvoke.CreatePopupMenu();
        if (menu.IsNull)
        {
            return;
        }

        try
        {
            AppendMenuString(menu, MenuToggleDictation, "Start / Stop Voice Recording");
            if (_onPreviewPill is not null)
            {
                AppendMenuString(menu, MenuPreviewPill, "Preview Floating Pill (5s)");
            }

            AppendMenuString(menu, MenuOpenHub, "Open Svaram...");
            AppendMenuString(menu, MenuOpenSetup, "Setup Guide");
            _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));

            if (_getSelectedMode is not null && _onSelectMode is not null)
            {
                AppendModeSubmenu(menu);
                _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
            }

            if (_onToggleFloatingPill is not null)
            {
                MENU_ITEM_FLAGS pillFlags = MENU_ITEM_FLAGS.MF_STRING;
                if (_getFloatingPillVisible?.Invoke() == true)
                {
                    pillFlags |= MENU_ITEM_FLAGS.MF_CHECKED;
                }

                AppendMenuString(menu, MenuToggleFloatingPill, "Toggle Floating Bottom Pill", pillFlags);
                _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
            }

            AppendMenuString(menu, MenuQuit, "Quit Svaram");

            PInvoke.GetCursorPos(out System.Drawing.Point pt);
            _ = PInvoke.SetForegroundWindow(hwnd);
            BOOL selected = PInvoke.TrackPopupMenuEx(
                menu,
                (uint)(TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON | TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD),
                pt.X,
                pt.Y,
                hwnd,
                null);
            _ = PInvoke.PostMessage(hwnd, PInvoke.WM_NULL, default, default);

            if (selected.Value != 0)
            {
                HandleMenuCommand((nuint)selected.Value);
            }
        }
        finally
        {
            _ = PInvoke.DestroyMenu(menu);
        }
    }

    private void AppendModeSubmenu(HMENU menu)
    {
        HMENU modeMenu = PInvoke.CreatePopupMenu();
        if (modeMenu.IsNull)
        {
            return;
        }

        OutputMode selectedMode = _getSelectedMode!();
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            MENU_ITEM_FLAGS flags = MENU_ITEM_FLAGS.MF_STRING;
            if (mode == selectedMode)
            {
                flags |= MENU_ITEM_FLAGS.MF_CHECKED;
            }

            AppendMenuString(modeMenu, ModeCommandId(mode), mode.GetTitle(), flags);
        }

        fixed (char* label = "Default Output Style")
        {
            _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_POPUP, (nuint)modeMenu.Value, new PCWSTR(label));
        }
    }

    private static void AppendMenuString(
        HMENU menu,
        nuint id,
        string text,
        MENU_ITEM_FLAGS flags = MENU_ITEM_FLAGS.MF_STRING)
    {
        fixed (char* ptr = text)
        {
            _ = PInvoke.AppendMenu(menu, flags, id, new PCWSTR(ptr));
        }
    }

    /// <summary>Maps an output mode to its stable tray submenu command id.</summary>
    internal static nuint ModeCommandId(OutputMode mode) => ModeCommandBase + (nuint)(int)mode;

    /// <summary>Resolves a tray submenu command id back to its output mode.</summary>
    internal static bool TryGetModeForCommand(nuint id, out OutputMode mode)
    {
        if (id >= ModeCommandBase)
        {
            int modeIndex = (int)(id - ModeCommandBase);
            if (modeIndex >= 0 && modeIndex < OutputModeExtensions.AllCases.Count)
            {
                mode = OutputModeExtensions.AllCases[modeIndex];
                return true;
            }
        }

        mode = default;
        return false;
    }

    private void HandleMenuCommand(nuint id)
    {
        if (id >= ModeCommandBase)
        {
            if (_onSelectMode is not null && TryGetModeForCommand(id, out OutputMode mode))
            {
                Dispatch(() => _onSelectMode(mode));
            }

            return;
        }

        Action? action = id switch
        {
            MenuOpenHub => _onOpenHub,
            MenuToggleDictation => _onToggleDictation,
            MenuPreviewPill => _onPreviewPill,
            MenuOpenSetup => _onOpenSetup,
            MenuToggleFloatingPill => _onToggleFloatingPill,
            MenuQuit => _onQuit,
            _ => null,
        };

        if (action is not null)
        {
            Dispatch(action);
        }
    }

    private void Dispatch(Action action)
    {
        if (_uiDispatcher is not null)
        {
            _uiDispatcher(action);
        }
        else
        {
            action();
        }
    }

    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == CallbackMessageId && t_activeThreadInstance is { } tray)
        {
            uint notifyEvent = unchecked((uint)lParam.Value & 0xFFFF);
            if (notifyEvent == PInvoke.WM_LBUTTONUP)
            {
                tray.HandleMenuCommand(MenuOpenHub);
            }
            else if (notifyEvent is PInvoke.WM_RBUTTONUP or PInvoke.WM_CONTEXTMENU)
            {
                tray.ShowContextMenu(hwnd);
            }

            return new LRESULT(0);
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }
}
