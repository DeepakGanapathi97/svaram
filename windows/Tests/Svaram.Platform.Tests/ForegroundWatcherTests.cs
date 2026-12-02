using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies ForegroundWatcher tracking, UWP child PID matching, edit-focus detection, and AttachThreadInput focus restoration.</summary>
public sealed class ForegroundWatcherTests
{
    /// <summary>Verifies current foreground HWND/PID tracking, ignored targets, edit focus, and UWP ApplicationFrameWindow child matching.</summary>
    [Fact]
    public void TracksForegroundAppIgnoresOwnAndShellWindowsAndDetectsOwnEditFocus()
    {
        FakeTimeProvider time = new();
        FakeForegroundInterop interop = new()
        {
            CurrentForegroundHwnd = new nint(201),
        };
        interop.Windows[new nint(100)] = new FakeWindow(ProcessId: 1000, ThreadId: 10, ClassName: "WinUIDesktopWin32WindowClass", Visible: true, Iconic: false);
        interop.Windows[new nint(201)] = new FakeWindow(ProcessId: 2000, ThreadId: 20, ClassName: "Notepad", Visible: true, Iconic: false);
        interop.Windows[new nint(301)] = new FakeWindow(ProcessId: 3000, ThreadId: 30, ClassName: "Shell_TrayWnd", Visible: true, Iconic: false);
        interop.Windows[new nint(401)] = new FakeWindow(ProcessId: 4000, ThreadId: 40, ClassName: "ApplicationFrameWindow", Visible: true, Iconic: false, UwpChildPid: 4500);

        interop.AppMetadata[2000] = ("Notepad", "notepad.exe");
        interop.AppMetadata[3000] = ("Shell Experience Host", "shellexperiencehost.exe");
        interop.AppMetadata[4000] = ("Application Frame Host", "applicationframehost.exe");

        bool customFocusFlag = false;
        using ForegroundWatcher watcher = new(interop, ownProcessId: 1000, timeProvider: time, isOwnTextFieldFocusedProvider: () => customFocusFlag);

        Assert.Equal((new nint(201), 2000), watcher.GetCurrentForeground());
        Assert.False(watcher.IsOwnAppFrontmost);
        Assert.False(watcher.IsOwnTextFieldFocused);

        List<ActiveAppContext> observedChanges = [];
        watcher.TargetAppChanged += (_, ctx) => observedChanges.Add(ctx);

        watcher.StartMonitoring();
        Assert.Equal("Notepad", watcher.LastTargetApp.AppName);
        Assert.Equal(2000, watcher.LastTargetApp.ProcessIdentifier);

        // Moving to own process updates IsOwnAppFrontmost/IsOwnTextFieldFocused, never overwrites LastTargetApp.
        interop.CurrentForegroundHwnd = new nint(100);
        interop.SimulateForegroundEvent(new nint(100));
        Assert.True(watcher.IsOwnAppFrontmost);
        Assert.False(watcher.IsOwnTextFieldFocused);
        customFocusFlag = true;
        Assert.True(watcher.IsOwnTextFieldFocused);
        Assert.Equal(2000, watcher.LastTargetApp.ProcessIdentifier);

        // Ignored shell overlay does not replace LastTargetApp.
        interop.CurrentForegroundHwnd = new nint(301);
        interop.SimulateForegroundEvent(new nint(301));
        Assert.Equal(2000, watcher.LastTargetApp.ProcessIdentifier);

        // UWP ApplicationFrameWindow matches resolved child CoreWindow PID.
        interop.CurrentForegroundHwnd = new nint(401);
        Assert.True(watcher.IsForegroundTarget(new ActiveAppContext("WhatsApp", "whatsapp.exe", processIdentifier: 4500)));
        Assert.False(watcher.IsForegroundTarget(new ActiveAppContext("Other", "other.exe", processIdentifier: 9999)));
        Assert.False(watcher.IsForegroundTarget(new ActiveAppContext("Empty", "", processIdentifier: 0)));

        // Win32 GetGUIThreadInfo fallback when no custom provider is supplied.
        using ForegroundWatcher fallbackWatcher = new(interop, ownProcessId: 1000, timeProvider: time);
        interop.CurrentForegroundHwnd = new nint(100);
        interop.FocusedChildByThread[10] = new nint(105);
        interop.WindowClassNames[new nint(105)] = "RichEdit50W";
        Assert.True(fallbackWatcher.IsOwnTextFieldFocused);
        interop.WindowClassNames[new nint(105)] = "Button";
        Assert.False(fallbackWatcher.IsOwnTextFieldFocused);

        watcher.StopMonitoring();
        Assert.Equal(1, interop.UnhookCount);
    }

    /// <summary>Verifies TryRestoreTargetFocusAsync never steals focus when already foreground, restores cleanly when moved, and detaches AttachThreadInput.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge.pasteText")]
    public async Task TryRestoreTargetFocusNeverStealsFocusWhenActiveAndDetachesAttachThreadInputCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeForegroundInterop interop = new()
        {
            OurThreadId = 1,
            CurrentForegroundHwnd = new nint(201),
        };
        interop.Windows[new nint(100)] = new FakeWindow(ProcessId: 1000, ThreadId: 10, ClassName: "SvaramWindow", Visible: true, Iconic: false);
        interop.Windows[new nint(201)] = new FakeWindow(ProcessId: 2000, ThreadId: 20, ClassName: "Notepad", Visible: true, Iconic: false);
        interop.Windows[new nint(202)] = new FakeWindow(ProcessId: 2500, ThreadId: 25, ClassName: "MinimizedApp", Visible: true, Iconic: true);
        interop.AppMetadata[2000] = ("Notepad", "notepad.exe");

        using ForegroundWatcher watcher = new(interop, ownProcessId: 1000, timeProvider: time);
        watcher.StartMonitoring();

        ActiveAppContext notepad = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);

        // 1. Already foreground -> immediate true, zero AttachThreadInput / SetForegroundWindow calls.
        Assert.True(await watcher.TryRestoreTargetFocusAsync(notepad, ct));
        Assert.Empty(interop.AttachCalls);
        Assert.Empty(interop.SetForegroundCalls);

        // 2. Focus moved to Svaram (100) -> AttachThreadInput(true) + SetForegroundWindow(201) + AttachThreadInput(false) BEFORE 35ms settle delay.
        interop.CurrentForegroundHwnd = new nint(100);
        interop.SetForegroundResult = true;
        interop.SwitchForegroundOnSet = true;

        Task<bool> restoreTask = watcher.TryRestoreTargetFocusAsync(notepad, ct);
        Assert.False(restoreTask.IsCompleted);
        Assert.Single(interop.SetForegroundCalls, new nint(201));
        Assert.Equal(0, interop.ActiveAttachedThreadCount); // Already detached before await!
        Assert.Contains(interop.AttachCalls, c => c.IsAttach && c.AttachTo == 10);
        Assert.Contains(interop.AttachCalls, c => c.IsAttach && c.AttachTo == 20);
        Assert.Contains(interop.AttachCalls, c => !c.IsAttach && c.AttachTo == 10);
        Assert.Contains(interop.AttachCalls, c => !c.IsAttach && c.AttachTo == 20);

        time.Advance(ForegroundWatcher.FocusRestoreSettleDelay);
        Assert.True(await restoreTask);

        // 3. SetForegroundWindow rejected by OS -> returns false without delay.
        interop.CurrentForegroundHwnd = new nint(100);
        interop.SetForegroundResult = false;
        interop.SwitchForegroundOnSet = false;
        Assert.False(await watcher.TryRestoreTargetFocusAsync(notepad, ct));
        Assert.Equal(0, interop.ActiveAttachedThreadCount);

        // 4. Minimized window cannot steal focus back -> returns false.
        ActiveAppContext minimized = new("Minimized", "min.exe", processIdentifier: 2500);
        Assert.False(await watcher.TryRestoreTargetFocusAsync(minimized, ct));

        // 5. EnumWindows fallback finds visible non-minimized window even if hook did not observe it first.
        interop.Windows[new nint(501)] = new FakeWindow(ProcessId: 5000, ThreadId: 50, ClassName: "Code", Visible: true, Iconic: false);
        interop.SetForegroundResult = true;
        interop.SwitchForegroundOnSet = true;
        ActiveAppContext vscode = new("VS Code", "code.exe", processIdentifier: 5000);
        Task<bool> enumFallbackTask = watcher.TryRestoreTargetFocusAsync(vscode, ct);
        time.Advance(ForegroundWatcher.FocusRestoreSettleDelay);
        Assert.True(await enumFallbackTask);
        Assert.Equal(new nint(501), interop.SetForegroundCalls[^1]);

        // 6. Cancellation mid-settle throws OperationCanceledException.
        interop.CurrentForegroundHwnd = new nint(100);
        using CancellationTokenSource cts = new();
        Task<bool> cancelledTask = watcher.TryRestoreTargetFocusAsync(notepad, cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);
        Assert.Equal(0, interop.ActiveAttachedThreadCount);

        // 7. Edge cases: null foreground (hwnd=0), metadata missing -> "Application", AttachThreadInput failure, and double Dispose.
        interop.CurrentForegroundHwnd = 0;
        Assert.Equal((0, 0), watcher.GetCurrentForeground());
        Assert.False(watcher.IsOwnTextFieldFocused);
        Assert.False(watcher.IsForegroundTarget(notepad));
        Assert.False(watcher.IsForegroundTarget(null!));
        Assert.False(await watcher.TryRestoreTargetFocusAsync(new ActiveAppContext("Empty", "", processIdentifier: 0), ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => watcher.TryRestoreTargetFocusAsync(null!, ct));

        interop.Windows[new nint(701)] = new FakeWindow(ProcessId: 7000, ThreadId: 70, ClassName: "CustomWin", Visible: true, Iconic: false);
        interop.SimulateForegroundEvent(new nint(701));
        Assert.Equal("Application", watcher.LastTargetApp.AppName);

        interop.AttachThreadInputResult = false;
        interop.CurrentForegroundHwnd = new nint(100);
        interop.SetForegroundResult = true;
        interop.SwitchForegroundOnSet = true;
        Task<bool> attachFailTask = watcher.TryRestoreTargetFocusAsync(new ActiveAppContext("Custom", "custom.exe", processIdentifier: 7000), ct);
        time.Advance(ForegroundWatcher.FocusRestoreSettleDelay);
        Assert.True(await attachFailTask);

        // Idempotent StartMonitoring/StopMonitoring and ObjectDisposedException after Dispose.
        watcher.StartMonitoring();
        watcher.StopMonitoring();
        watcher.StopMonitoring();
        watcher.Dispose();
        watcher.Dispose();
        Assert.Throws<ObjectDisposedException>(() => watcher.StartMonitoring());
    }

    private sealed record FakeWindow(int ProcessId, uint ThreadId, string ClassName, bool Visible, bool Iconic, int? UwpChildPid = null);

    private sealed class FakeForegroundInterop : IForegroundInterop
    {
        private Action<nint>? _callback;

        public uint OurThreadId { get; set; } = 1;
        public nint CurrentForegroundHwnd { get; set; }
        public bool AttachThreadInputResult { get; set; } = true;
        public bool SetForegroundResult { get; set; } = true;
        public bool SwitchForegroundOnSet { get; set; } = true;
        public int UnhookCount { get; private set; }
        public int ActiveAttachedThreadCount { get; private set; }
        public Dictionary<nint, FakeWindow> Windows { get; } = [];
        public Dictionary<int, (string AppName, string BundleId)> AppMetadata { get; } = [];
        public Dictionary<uint, nint> FocusedChildByThread { get; } = [];
        public Dictionary<nint, string> WindowClassNames { get; } = [];
        public List<(uint Attach, uint AttachTo, bool IsAttach)> AttachCalls { get; } = [];
        public List<nint> SetForegroundCalls { get; } = [];

        public void SimulateForegroundEvent(nint hwnd) => _callback?.Invoke(hwnd);

        public nint GetForegroundWindow() => CurrentForegroundHwnd;

        public uint GetWindowThreadProcessId(nint hwnd, out int processId)
        {
            if (Windows.TryGetValue(hwnd, out FakeWindow? win))
            {
                processId = win.ProcessId;
                return win.ThreadId;
            }

            processId = 0;
            return 0;
        }

        public uint GetCurrentThreadId() => OurThreadId;

        public bool IsWindow(nint hwnd) => Windows.ContainsKey(hwnd);

        public bool IsWindowVisible(nint hwnd) => Windows.TryGetValue(hwnd, out FakeWindow? win) && win.Visible;

        public bool IsIconic(nint hwnd) => Windows.TryGetValue(hwnd, out FakeWindow? win) && win.Iconic;

        public string GetWindowClassName(nint hwnd)
        {
            if (WindowClassNames.TryGetValue(hwnd, out string? cls))
            {
                return cls;
            }

            return Windows.TryGetValue(hwnd, out FakeWindow? win) ? win.ClassName : string.Empty;
        }

        public nint GetFocusedChildWindow(uint threadId) =>
            FocusedChildByThread.TryGetValue(threadId, out nint child) ? child : 0;

        public bool TryGetProcessAppMetadata(int processId, out string appName, out string bundleId)
        {
            if (AppMetadata.TryGetValue(processId, out (string AppName, string BundleId) meta))
            {
                appName = meta.AppName;
                bundleId = meta.BundleId;
                return true;
            }

            appName = string.Empty;
            bundleId = string.Empty;
            return false;
        }

        public int? FindMatchingChildWindowProcessId(nint parentHwnd, int targetProcessId)
        {
            if (Windows.TryGetValue(parentHwnd, out FakeWindow? win) && win.UwpChildPid == targetProcessId)
            {
                return targetProcessId;
            }

            return null;
        }

        public nint FindVisibleTopLevelWindowForProcess(int targetProcessId)
        {
            foreach ((nint hwnd, FakeWindow win) in Windows)
            {
                if (win.Visible && !win.Iconic && (win.ProcessId == targetProcessId || win.UwpChildPid == targetProcessId))
                {
                    return hwnd;
                }
            }

            return 0;
        }

        public bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach)
        {
            AttachCalls.Add((idAttach, idAttachTo, attach));
            if (!AttachThreadInputResult)
            {
                return false;
            }

            ActiveAttachedThreadCount += attach ? 1 : -1;
            return true;
        }

        public bool SetForegroundWindow(nint hwnd)
        {
            SetForegroundCalls.Add(hwnd);
            if (SetForegroundResult && SwitchForegroundOnSet)
            {
                CurrentForegroundHwnd = hwnd;
            }

            return SetForegroundResult;
        }

        public IDisposable StartWinEventForegroundMonitor(Action<nint> onForegroundHwndChanged)
        {
            _callback = onForegroundHwndChanged;
            return new Subscription(() =>
            {
                _callback = null;
                UnhookCount++;
            });
        }

        private sealed class Subscription(Action onDispose) : IDisposable
        {
            public void Dispose() => onDispose();
        }
    }
}
