using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

internal interface IForegroundInterop
{
    nint GetForegroundWindow();

    uint GetWindowThreadProcessId(nint hwnd, out int processId);

    uint GetCurrentThreadId();

    bool IsWindow(nint hwnd);

    bool IsWindowVisible(nint hwnd);

    bool IsIconic(nint hwnd);

    string GetWindowClassName(nint hwnd);

    nint GetFocusedChildWindow(uint threadId);

    bool TryGetProcessAppMetadata(int processId, out string appName, out string bundleId);

    int? FindMatchingChildWindowProcessId(nint parentHwnd, int targetProcessId);

    nint FindVisibleTopLevelWindowForProcess(int targetProcessId);

    bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    bool SetForegroundWindow(nint hwnd);

    IDisposable StartWinEventForegroundMonitor(Action<nint> onForegroundHwndChanged);
}

internal sealed unsafe class Win32ForegroundInterop : IForegroundInterop
{
    private const string ApplicationFrameWindowClass = "ApplicationFrameWindow";

    public nint GetForegroundWindow() => (nint)PInvoke.GetForegroundWindow().Value;

    public uint GetWindowThreadProcessId(nint hwnd, out int processId)
    {
        if (hwnd == 0)
        {
            processId = 0;
            return 0;
        }

        uint pid = 0;
        uint threadId = PInvoke.GetWindowThreadProcessId(new HWND((void*)hwnd), &pid);
        processId = unchecked((int)pid);
        return threadId;
    }

    public uint GetCurrentThreadId() => PInvoke.GetCurrentThreadId();

    public bool IsWindow(nint hwnd) => hwnd != 0 && PInvoke.IsWindow(new HWND((void*)hwnd));

    public bool IsWindowVisible(nint hwnd) => hwnd != 0 && PInvoke.IsWindowVisible(new HWND((void*)hwnd));

    public bool IsIconic(nint hwnd) => hwnd != 0 && PInvoke.IsIconic(new HWND((void*)hwnd));

    public string GetWindowClassName(nint hwnd)
    {
        if (hwnd == 0)
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[256];
        fixed (char* ptr = buffer)
        {
            int length = PInvoke.GetClassName(new HWND((void*)hwnd), ptr, buffer.Length);
            return length > 0 ? new string(buffer[..length]) : string.Empty;
        }
    }

    public nint GetFocusedChildWindow(uint threadId)
    {
        if (threadId == 0)
        {
            return 0;
        }

        GUITHREADINFO info = new()
        {
            cbSize = (uint)sizeof(GUITHREADINFO),
        };
        return PInvoke.GetGUIThreadInfo(threadId, ref info) ? (nint)info.hwndFocus.Value : 0;
    }

    public bool TryGetProcessAppMetadata(int processId, out string appName, out string bundleId)
    {
        appName = string.Empty;
        bundleId = string.Empty;
        if (processId <= 0)
        {
            return false;
        }

        using SafeFileHandle processHandle = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION,
            bInheritHandle: false,
            dwProcessId: unchecked((uint)processId));
        if (processHandle.IsInvalid)
        {
            return false;
        }

        char[] pathBuffer = new char[1024];
        uint length = (uint)pathBuffer.Length;
        if (!PInvoke.QueryFullProcessImageName(
                processHandle,
                PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32,
                pathBuffer,
                ref length)
            || length == 0)
        {
            return false;
        }

        string exePath = new(pathBuffer, 0, checked((int)length));
        string fileName = Path.GetFileName(exePath);
        bundleId = fileName.ToLowerInvariant();

        try
        {
            string? description = FileVersionInfo.GetVersionInfo(exePath).FileDescription;
            appName = string.IsNullOrWhiteSpace(description)
                ? Path.GetFileNameWithoutExtension(exePath)
                : description.Trim();
        }
        catch
        {
            appName = Path.GetFileNameWithoutExtension(exePath);
        }

        return !string.IsNullOrEmpty(bundleId);
    }

    public int? FindMatchingChildWindowProcessId(nint parentHwnd, int targetProcessId)
    {
        if (parentHwnd == 0 || targetProcessId <= 0)
        {
            return null;
        }

        int? matchedPid = null;
        WNDENUMPROC callback = (childHwnd, lParam) =>
        {
            _ = lParam;
            uint childPid = 0;
            _ = PInvoke.GetWindowThreadProcessId(childHwnd, &childPid);
            if (unchecked((int)childPid) == targetProcessId)
            {
                matchedPid = targetProcessId;
                return false;
            }

            return true;
        };

        _ = PInvoke.EnumChildWindows(new HWND((void*)parentHwnd), callback, default);
        GC.KeepAlive(callback);
        return matchedPid;
    }

    public nint FindVisibleTopLevelWindowForProcess(int targetProcessId)
    {
        if (targetProcessId <= 0)
        {
            return 0;
        }

        nint found = 0;
        WNDENUMPROC callback = (hwnd, lParam) =>
        {
            _ = lParam;
            if (!PInvoke.IsWindowVisible(hwnd) || PInvoke.IsIconic(hwnd))
            {
                return true;
            }

            uint pid = 0;
            _ = PInvoke.GetWindowThreadProcessId(hwnd, &pid);
            if (unchecked((int)pid) == targetProcessId)
            {
                found = (nint)hwnd.Value;
                return false;
            }

            nint rawHwnd = (nint)hwnd.Value;
            if (string.Equals(GetWindowClassName(rawHwnd), ApplicationFrameWindowClass, StringComparison.Ordinal)
                && FindMatchingChildWindowProcessId(rawHwnd, targetProcessId) == targetProcessId)
            {
                found = rawHwnd;
                return false;
            }

            return true;
        };

        _ = PInvoke.EnumWindows(callback, default);
        GC.KeepAlive(callback);
        return found;
    }

    public bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach) =>
        PInvoke.AttachThreadInput(idAttach, idAttachTo, attach);

    public bool SetForegroundWindow(nint hwnd) =>
        hwnd != 0 && PInvoke.SetForegroundWindow(new HWND((void*)hwnd));

    public IDisposable StartWinEventForegroundMonitor(Action<nint> onForegroundHwndChanged) =>
        new WinEventForegroundSubscription(onForegroundHwndChanged);

    private sealed class WinEventForegroundSubscription : IDisposable
    {
        private readonly Action<nint> _onForegroundHwndChanged;
        private readonly ManualResetEventSlim _ready = new(false);
        private readonly Thread _thread;
        private uint _threadId;
        private volatile bool _stopped;
        private bool _disposed;

        public WinEventForegroundSubscription(Action<nint> onForegroundHwndChanged)
        {
            _onForegroundHwndChanged = onForegroundHwndChanged;
            _thread = new Thread(RunMessageLoop)
            {
                IsBackground = true,
                Name = "Svaram.ForegroundWatcher",
            };
            _thread.Start();
            _ready.Wait();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stopped = true;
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

        private void RunMessageLoop()
        {
            uint tid = PInvoke.GetCurrentThreadId();
            Volatile.Write(ref _threadId, tid);

            // Ensure the thread message queue exists before signaling readiness for WM_QUIT.
            MSG initMsg = default;
            _ = PInvoke.PeekMessage(out initMsg, HWND.Null, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);

            WINEVENTPROC winEventProc = HandleWinEvent;
            using UnhookWinEventSafeHandle hook = PInvoke.SetWinEventHook(
                PInvoke.EVENT_SYSTEM_FOREGROUND,
                PInvoke.EVENT_SYSTEM_FOREGROUND,
                null,
                winEventProc,
                0,
                0,
                PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);

            _ready.Set();

            if (hook.IsInvalid || _stopped)
            {
                GC.KeepAlive(winEventProc);
                return;
            }

            while (!_stopped)
            {
                BOOL result = PInvoke.GetMessage(out MSG msg, HWND.Null, 0, 0);
                if (result.Value <= 0)
                {
                    break;
                }

                _ = PInvoke.TranslateMessage(in msg);
                _ = PInvoke.DispatchMessage(in msg);
            }

            GC.KeepAlive(winEventProc);
        }

        private void HandleWinEvent(
            HWINEVENTHOOK hWinEventHook,
            uint eventId,
            HWND hwnd,
            int idObject,
            int idChild,
            uint idEventThread,
            uint dwmsEventTime)
        {
            _ = hWinEventHook;
            _ = eventId;
            _ = idObject;
            _ = idChild;
            _ = idEventThread;
            _ = dwmsEventTime;

            if (_stopped || hwnd.Value is null || idObject != 0)
            {
                return;
            }

            try
            {
                _onForegroundHwndChanged((nint)hwnd.Value);
            }
            catch
            {
                // Keep the WinEvent message loop healthy even if a subscriber throws.
            }
        }
    }
}
