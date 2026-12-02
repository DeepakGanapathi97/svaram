using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Tracks foreground HWND ownership, focus state, and non-stealing target focus restoration.</summary>
public sealed class ForegroundWatcher : IForegroundWatcher
{
    /// <summary>Settle duration awaited after restoring focus to another window before sending paste input.</summary>
    // macOS: AccessibilityBridge.pasteText (35_000_000 ns)
    public static readonly TimeSpan FocusRestoreSettleDelay = TimeSpan.FromMilliseconds(35);

    private const string ApplicationFrameWindowClass = "ApplicationFrameWindow";

    private static readonly HashSet<string> IgnoredBundleIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "com.deepakganapathi.svaram",
        "com.deepakganapathi.svaram.exe",
        "com.deepakganapathi.svara",
        "svaram.exe",
        "svara.exe",
        "shellexperiencehost.exe",
        "startmenuexperiencehost.exe",
        "lockapp.exe",
    };

    private static readonly HashSet<string> IgnoredAppNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Svaram",
        "Svara",
    };

    private static readonly HashSet<string> EditableWin32ClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Edit",
        "RichEdit",
        "RichEdit20A",
        "RichEdit20W",
        "RichEdit50W",
        "RICHEDIT60W",
        "RichEditD2DPT",
    };

    private readonly IForegroundInterop _interop;
    private readonly TimeProvider _timeProvider;
    private readonly Func<bool>? _isOwnTextFieldFocusedProvider;
    private readonly Lock _sync = new();
    private readonly Dictionary<int, nint> _trackedHwndsByPid = [];

    private IDisposable? _hookSubscription;
    private ActiveAppContext _lastTargetApp = ActiveAppContext.Empty;
    private nint _lastTargetHwnd;
    private bool _disposed;

    /// <summary>Initializes a new <see cref="ForegroundWatcher"/> monitoring real Windows foreground changes.</summary>
    public ForegroundWatcher(
        IProcessInfo? processInfo = null,
        TimeProvider? timeProvider = null,
        Func<bool>? isOwnTextFieldFocusedProvider = null)
        : this(
            new Win32ForegroundInterop(),
            processInfo?.CurrentProcessId ?? Environment.ProcessId,
            timeProvider,
            isOwnTextFieldFocusedProvider)
    {
    }

    internal ForegroundWatcher(
        IForegroundInterop interop,
        int ownProcessId,
        TimeProvider? timeProvider = null,
        Func<bool>? isOwnTextFieldFocusedProvider = null)
    {
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        OwnProcessId = ownProcessId > 0 ? ownProcessId : Environment.ProcessId;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _isOwnTextFieldFocusedProvider = isOwnTextFieldFocusedProvider;
    }

    /// <inheritdoc />
    public int OwnProcessId { get; }

    /// <inheritdoc />
    public bool IsOwnAppFrontmost
    {
        get
        {
            (_, int pid) = GetCurrentForeground();
            return pid > 0 && pid == OwnProcessId;
        }
    }

    /// <inheritdoc />
    public bool IsOwnTextFieldFocused
    {
        get
        {
            if (!IsOwnAppFrontmost)
            {
                return false;
            }

            if (_isOwnTextFieldFocusedProvider is not null)
            {
                return _isOwnTextFieldFocusedProvider();
            }

            (nint fgHwnd, _) = GetCurrentForeground();
            if (fgHwnd == 0)
            {
                return false;
            }

            uint threadId = _interop.GetWindowThreadProcessId(fgHwnd, out _);
            nint focusedChild = _interop.GetFocusedChildWindow(threadId);
            nint targetControl = focusedChild != 0 ? focusedChild : fgHwnd;
            string className = _interop.GetWindowClassName(targetControl);
            return EditableWin32ClassNames.Contains(className);
        }
    }

    /// <inheritdoc />
    public ActiveAppContext LastTargetApp
    {
        get
        {
            lock (_sync)
            {
                return _lastTargetApp;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler<ActiveAppContext>? TargetAppChanged;

    /// <summary>Returns the current OS foreground window handle and owning process identifier.</summary>
    public (nint WindowHandle, int ProcessId) GetCurrentForeground()
    {
        nint hwnd = _interop.GetForegroundWindow();
        if (hwnd == 0)
        {
            return (0, 0);
        }

        _ = _interop.GetWindowThreadProcessId(hwnd, out int pid);
        return (hwnd, pid);
    }

    /// <inheritdoc />
    public void StartMonitoring()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_sync)
        {
            if (_hookSubscription is not null)
            {
                return;
            }
        }

        nint initialHwnd = _interop.GetForegroundWindow();
        if (initialHwnd != 0)
        {
            HandleForegroundActivated(initialHwnd);
        }

        IDisposable subscription = _interop.StartWinEventForegroundMonitor(HandleForegroundActivated);
        bool keepSubscription = false;
        lock (_sync)
        {
            if (!_disposed && _hookSubscription is null)
            {
                _hookSubscription = subscription;
                keepSubscription = true;
            }
        }

        if (!keepSubscription)
        {
            subscription.Dispose();
        }
    }

    /// <inheritdoc />
    public void StopMonitoring()
    {
        IDisposable? subscription;
        lock (_sync)
        {
            subscription = _hookSubscription;
            _hookSubscription = null;
        }

        subscription?.Dispose();
    }

    /// <inheritdoc />
    public bool IsForegroundTarget(ActiveAppContext target)
    {
        if (target is null || target.ProcessIdentifier <= 0)
        {
            return false;
        }

        (nint hwnd, int fgPid) = GetCurrentForeground();
        if (hwnd == 0 || fgPid <= 0)
        {
            return false;
        }

        if (fgPid == target.ProcessIdentifier)
        {
            RecordObservedHwnd(fgPid, hwnd);
            return true;
        }

        if (string.Equals(_interop.GetWindowClassName(hwnd), ApplicationFrameWindowClass, StringComparison.Ordinal)
            && _interop.FindMatchingChildWindowProcessId(hwnd, target.ProcessIdentifier) == target.ProcessIdentifier)
        {
            RecordObservedHwnd(target.ProcessIdentifier, hwnd);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        cancellationToken.ThrowIfCancellationRequested();

        if (target.ProcessIdentifier <= 0)
        {
            return false;
        }

        // Never steal focus when the target window is already foreground.
        if (IsForegroundTarget(target))
        {
            return true;
        }

        nint targetHwnd = ResolveRestorableTargetHwnd(target.ProcessIdentifier);
        if (targetHwnd == 0)
        {
            return false;
        }

        bool setRequested = AttachAndSetForeground(targetHwnd);
        if (!setRequested)
        {
            return IsForegroundTarget(target);
        }

        await Task.Delay(FocusRestoreSettleDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
        return IsForegroundTarget(target);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopMonitoring();
        TargetAppChanged = null;
    }

    private void HandleForegroundActivated(nint hwnd)
    {
        if (_disposed || hwnd == 0)
        {
            return;
        }

        _ = _interop.GetWindowThreadProcessId(hwnd, out int pid);
        if (pid <= 0 || pid == OwnProcessId)
        {
            return;
        }

        if (!_interop.TryGetProcessAppMetadata(pid, out string appName, out string bundleId))
        {
            appName = "Application";
            bundleId = string.Empty;
        }

        if (IsIgnoredTarget(bundleId, appName, pid))
        {
            return;
        }

        ActiveAppContext context = new(
            appName: appName,
            bundleId: bundleId,
            category: ActiveAppContext.Categorize(bundleId, appName),
            processIdentifier: pid);

        lock (_sync)
        {
            _lastTargetHwnd = hwnd;
            _trackedHwndsByPid[pid] = hwnd;
            _lastTargetApp = context;
        }

        TargetAppChanged?.Invoke(this, context);
    }

    private bool IsIgnoredTarget(string bundleId, string appName, int pid) =>
        pid <= 0
        || pid == OwnProcessId
        || IgnoredBundleIds.Contains(bundleId)
        || IgnoredAppNames.Contains(appName);

    private void RecordObservedHwnd(int processId, nint hwnd)
    {
        if (processId <= 0 || hwnd == 0)
        {
            return;
        }

        lock (_sync)
        {
            _trackedHwndsByPid[processId] = hwnd;
        }
    }

    private nint ResolveRestorableTargetHwnd(int processId)
    {
        nint candidate = 0;
        lock (_sync)
        {
            if (_lastTargetHwnd != 0 && _lastTargetApp.ProcessIdentifier == processId)
            {
                candidate = _lastTargetHwnd;
            }
            else if (_trackedHwndsByPid.TryGetValue(processId, out nint tracked))
            {
                candidate = tracked;
            }
        }

        if (IsValidRestorableHwnd(candidate, processId))
        {
            return candidate;
        }

        nint discovered = _interop.FindVisibleTopLevelWindowForProcess(processId);
        if (discovered != 0)
        {
            RecordObservedHwnd(processId, discovered);
        }

        return discovered;
    }

    private bool IsValidRestorableHwnd(nint hwnd, int expectedProcessId)
    {
        if (hwnd == 0 || !_interop.IsWindow(hwnd) || !_interop.IsWindowVisible(hwnd) || _interop.IsIconic(hwnd))
        {
            return false;
        }

        _ = _interop.GetWindowThreadProcessId(hwnd, out int pid);
        if (pid == expectedProcessId)
        {
            return true;
        }

        return string.Equals(_interop.GetWindowClassName(hwnd), ApplicationFrameWindowClass, StringComparison.Ordinal)
            && _interop.FindMatchingChildWindowProcessId(hwnd, expectedProcessId) == expectedProcessId;
    }

    private bool AttachAndSetForeground(nint targetHwnd)
    {
        uint ourThreadId = _interop.GetCurrentThreadId();
        nint currentFgHwnd = _interop.GetForegroundWindow();
        uint fgThreadId = currentFgHwnd != 0 ? _interop.GetWindowThreadProcessId(currentFgHwnd, out _) : 0;
        uint targetThreadId = _interop.GetWindowThreadProcessId(targetHwnd, out _);

        if (targetThreadId == 0)
        {
            return false;
        }

        bool attachedFg = false;
        bool attachedTarget = false;
        try
        {
            if (fgThreadId != 0 && fgThreadId != ourThreadId)
            {
                attachedFg = _interop.AttachThreadInput(ourThreadId, fgThreadId, attach: true);
            }

            if (targetThreadId != ourThreadId && targetThreadId != fgThreadId)
            {
                attachedTarget = _interop.AttachThreadInput(ourThreadId, targetThreadId, attach: true);
            }

            return _interop.SetForegroundWindow(targetHwnd);
        }
        finally
        {
            if (attachedTarget)
            {
                _ = _interop.AttachThreadInput(ourThreadId, targetThreadId, attach: false);
            }

            if (attachedFg)
            {
                _ = _interop.AttachThreadInput(ourThreadId, fgThreadId, attach: false);
            }
        }
    }
}
