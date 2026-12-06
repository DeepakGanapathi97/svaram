using System.Diagnostics.CodeAnalysis;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

/// <summary>Hosts a real Win32 EDIT window on a dedicated message-pump thread for interactive Windows paste tests.</summary>
[ExcludeFromCodeCoverage]
internal sealed unsafe class Win32TestEditWindow : IDisposable
{
    private const uint EmSetLimitText = 0x00C5;
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _thread;
    private uint _threadId;
    private nint _hwnd;
    private volatile bool _disposed;

    private Win32TestEditWindow(string title)
    {
        _thread = new Thread(() => RunWindowThread(title))
        {
            IsBackground = true,
            Name = "Svaram.InteractiveTestWindow",
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait();
    }

    public nint Handle => Volatile.Read(ref _hwnd);

    public static Win32TestEditWindow CreateAndFocus(string title) => new(title);

    public string ReadText()
    {
        nint hwnd = Handle;
        if (hwnd == 0)
        {
            return string.Empty;
        }

        int len = (int)PInvoke.SendMessage(new HWND((void*)hwnd), PInvoke.WM_GETTEXTLENGTH, default, default).Value;
        if (len <= 0)
        {
            return string.Empty;
        }

        char[] buffer = new char[len + 1];
        fixed (char* ptr = buffer)
        {
            int copied = (int)PInvoke.SendMessage(
                new HWND((void*)hwnd),
                PInvoke.WM_GETTEXT,
                new WPARAM((nuint)buffer.Length),
                new LPARAM((nint)ptr)).Value;
            return copied > 0 ? new string(buffer, 0, Math.Min(copied, len)) : string.Empty;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        uint tid = Volatile.Read(ref _threadId);
        if (tid != 0)
        {
            _ = PInvoke.PostThreadMessage(tid, PInvoke.WM_QUIT, default, default);
        }

        if (Environment.CurrentManagedThreadId != _thread.ManagedThreadId)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _ready.Dispose();
    }

    private void RunWindowThread(string title)
    {
        Volatile.Write(ref _threadId, PInvoke.GetCurrentThreadId());

        WINDOW_STYLE style = WINDOW_STYLE.WS_OVERLAPPEDWINDOW
            | WINDOW_STYLE.WS_VISIBLE
            | (WINDOW_STYLE)0x0004; // ES_MULTILINE

        _ = title;
        using SafeWindowHandle windowHandle = new(PInvoke.CreateWindowEx(
            dwExStyle: 0,
            lpClassName: "EDIT",
            lpWindowName: string.Empty,
            dwStyle: style,
            X: 100,
            Y: 100,
            nWidth: 480,
            nHeight: 240,
            hWndParent: HWND.Null,
            hMenu: null,
            hInstance: null,
            lpParam: null));

        if (!windowHandle.IsInvalid)
        {
            HWND hwnd = windowHandle.AsHwnd();
            Volatile.Write(ref _hwnd, (nint)hwnd.Value);
            _ = PInvoke.SendMessage(hwnd, EmSetLimitText, new WPARAM(0), default);
            _ = PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOWNORMAL);
            _ = PInvoke.SetForegroundWindow(hwnd);
            _ = PInvoke.SetFocus(hwnd);
        }

        _ready.Set();

        while (!_disposed)
        {
            BOOL result = PInvoke.GetMessage(out MSG msg, HWND.Null, 0, 0);
            if (result.Value <= 0)
            {
                break;
            }

            _ = PInvoke.TranslateMessage(in msg);
            _ = PInvoke.DispatchMessage(in msg);
        }

        Volatile.Write(ref _hwnd, 0);
    }
}
