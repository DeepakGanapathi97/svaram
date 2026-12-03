using System.Runtime.InteropServices;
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

    [ThreadStatic]
    private static TrayIcon? t_activeThreadInstance;

    private readonly string _tooltip;
    private readonly string? _iconFilePath;
    private readonly Action _onOpenHub;
    private readonly Action _onToggleDictation;
    private readonly Action _onOpenSetup;
    private readonly Action _onQuit;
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
        string tooltip = "Svaram",
        string? iconFilePath = null,
        Action<Action>? uiDispatcher = null)
    {
        _onOpenHub = onOpenHub ?? throw new ArgumentNullException(nameof(onOpenHub));
        _onToggleDictation = onToggleDictation ?? throw new ArgumentNullException(nameof(onToggleDictation));
        _onOpenSetup = onOpenSetup ?? throw new ArgumentNullException(nameof(onOpenSetup));
        _onQuit = onQuit ?? throw new ArgumentNullException(nameof(onQuit));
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
            AppendMenuString(menu, MenuOpenHub, "Open Svaram");
            AppendMenuString(menu, MenuToggleDictation, "Start / Stop Dictation");
            AppendMenuString(menu, MenuOpenSetup, "Setup Guide");
            _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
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

    private static void AppendMenuString(HMENU menu, nuint id, string text)
    {
        fixed (char* ptr = text)
        {
            _ = PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_STRING, id, new PCWSTR(ptr));
        }
    }

    private void HandleMenuCommand(nuint id)
    {
        Action? action = id switch
        {
            MenuOpenHub => _onOpenHub,
            MenuToggleDictation => _onToggleDictation,
            MenuOpenSetup => _onOpenSetup,
            MenuQuit => _onQuit,
            _ => null,
        };

        if (action is null)
        {
            return;
        }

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
