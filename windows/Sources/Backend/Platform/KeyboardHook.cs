using System.Collections.Concurrent;
using System.ComponentModel;
using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Global Windows low-level keyboard hook implementing <see cref="IHotkeySource"/> on a dedicated message-loop thread.</summary>
// macOS: GlobalHotkeyService
public sealed class KeyboardHook : IHotkeySource
{
    internal const nuint MaskKeyExtraInfo = 0x5356_4D4Bu;
    private const uint WmAppReinstallHook = RawLowLevelKeyEvent.WmApp + 1;
    private const uint WmAppSyncHotkey = RawLowLevelKeyEvent.WmApp + 2;
    private const uint WmAppExpireDoubleTap = RawLowLevelKeyEvent.WmApp + 3;
    private const int DefaultStopJoinTimeoutMs = 2_000;
    private const int ProcessExitJoinTimeoutMs = 500;

    // Windows: Default LowLevelHooksTimeout can be as low as 200-300 ms; trigger proactive reinstall below that ceiling.
    private static readonly TimeSpan DefaultSlowCallbackThreshold = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan DefaultWatchdogInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SleepDriftTolerance = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TickReanchorThreshold = TimeSpan.FromDays(10);
    private static readonly SendOrPostCallback PostActionDelegate = static state => ((Action)state!)();

    private readonly IKeyboardHookBackend _backend;
    private readonly HotkeyStateMachine _stateMachine;
    private readonly TimeProvider _timeProvider;
    private readonly Action<Action>? _explicitDispatcher;
    private readonly Action<KeyboardHookLogEvent>? _logSink;
    private readonly nuint? _acceptedTestExtraInfo;
    private readonly Func<HotkeyKeyEvent, HotkeyDecision, HotkeyDecision>? _decisionEvaluator;
    private readonly TimeSpan _slowCallbackThreshold;
    private readonly TimeSpan _watchdogInterval;

    private readonly Lock _sessionLock = new();
    private readonly Lock _statusLock = new();
    private readonly Lock _dispatchLock = new();
    private readonly Lock _doubleTapTimerLock = new();

    private readonly Action _raiseStartAction;
    private readonly Action _raisePromoteAction;
    private readonly Action _raiseStopAction;
    private readonly Action _raiseCancelLoudAction;
    private readonly Action _raiseCancelSilentAction;

    private HookSession? _activeSession;
    private ITimer? _doubleTapTimer;
    private SynchronizationContext? _capturedSyncContext;
    private BlockingCollection<Action>? _fallbackQueue;
    private Thread? _fallbackThread;
    private int _fallbackThreadManagedId;
    private bool _processExitRegistered;

    private int _selectedHotkeyRaw;
    private CustomHotkeyBinding? _customHotkey;
    private Action<IReadOnlyList<int>, bool>? _shortcutCaptureCallback;
    private long _captureEpoch;
    private long _hookCaptureEpoch;
    private readonly HashSet<int> _captureKeysDown = [];
    private bool _areTriggerModifiersDown;
    private int _reinstallCount;
    private int _reinstallPending;
    private int _disposed;
    private KeyboardHookStatus _hookStatus = KeyboardHookStatus.Stopped;

    private uint? _lastRawTick;
    private DateTimeOffset _lastResolvedTime;
    private DateTimeOffset _lastClockSample;
    private long _lastWatchdogStamp;

    /// <summary>Initializes a global low-level Windows keyboard hook.</summary>
    public KeyboardHook(
        HotkeyOption selectedHotkey = HotkeyOptionExtensions.Default,
        Action<Action>? stateDispatcher = null,
        TimeProvider? timeProvider = null,
        Action<KeyboardHookLogEvent>? logSink = null)
        : this(
            new Win32KeyboardHookBackend(),
            selectedHotkey,
            stateDispatcher,
            timeProvider,
            logSink,
            acceptedTestExtraInfo: null,
            decisionEvaluator: null,
            slowCallbackThreshold: null,
            watchdogInterval: null)
    {
    }

    internal KeyboardHook(
        IKeyboardHookBackend backend,
        HotkeyOption selectedHotkey = HotkeyOptionExtensions.Default,
        Action<Action>? stateDispatcher = null,
        TimeProvider? timeProvider = null,
        Action<KeyboardHookLogEvent>? logSink = null,
        nuint? acceptedTestExtraInfo = null,
        Func<HotkeyKeyEvent, HotkeyDecision, HotkeyDecision>? decisionEvaluator = null,
        TimeSpan? slowCallbackThreshold = null,
        TimeSpan? watchdogInterval = null)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _explicitDispatcher = stateDispatcher;
        _capturedSyncContext = SynchronizationContext.Current;
        _logSink = logSink;
        _acceptedTestExtraInfo = acceptedTestExtraInfo;
        _decisionEvaluator = decisionEvaluator;

        TimeSpan slowThreshold = slowCallbackThreshold ?? DefaultSlowCallbackThreshold;
        if (slowThreshold <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(slowCallbackThreshold));
        }

        TimeSpan watchdog = watchdogInterval ?? DefaultWatchdogInterval;
        if (watchdog != Timeout.InfiniteTimeSpan && watchdog <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(watchdogInterval));
        }

        _slowCallbackThreshold = slowThreshold;
        _watchdogInterval = watchdog;
        _selectedHotkeyRaw = (int)selectedHotkey;

        _stateMachine = new HotkeyStateMachine(
            selectedHotkey,
            QueryEffectiveRecording,
            QueryEffectiveSessionActive,
            _timeProvider,
            QueryEffectiveLocked);

        _raiseStartAction = () => StartRequested?.Invoke(this, EventArgs.Empty);
        _raisePromoteAction = () => PromoteToLockedRequested?.Invoke(this, EventArgs.Empty);
        _raiseStopAction = () => StopRequested?.Invoke(this, EventArgs.Empty);
        _raiseCancelLoudAction = () => CancelRequested?.Invoke(this, HotkeyCancelEventArgs.LoudCancel);
        _raiseCancelSilentAction = () => CancelRequested?.Invoke(this, HotkeyCancelEventArgs.SilentCancel);
    }

    /// <inheritdoc />
    public HotkeyOption SelectedHotkey
    {
        get => (HotkeyOption)Volatile.Read(ref _selectedHotkeyRaw);
        set
        {
            int raw = (int)value;
            if (Interlocked.Exchange(ref _selectedHotkeyRaw, raw) == raw)
            {
                return;
            }

            HookSession? session = Volatile.Read(ref _activeSession);
            if (session is not null && session.NativeThreadId != 0)
            {
                _backend.PostThreadCustomMessage(session.NativeThreadId, WmAppSyncHotkey);
            }
        }
    }

    /// <inheritdoc />
    public CustomHotkeyBinding? CustomHotkey
    {
        get => Volatile.Read(ref _customHotkey);
        set
        {
            CustomHotkeyBinding? previous = Interlocked.Exchange(ref _customHotkey, value);
            if (Equals(previous, value))
            {
                return;
            }

            HookSession? session = Volatile.Read(ref _activeSession);
            if (session is not null && session.NativeThreadId != 0)
            {
                _backend.PostThreadCustomMessage(session.NativeThreadId, WmAppSyncHotkey);
            }
        }
    }

    /// <inheritdoc />
    public bool AreTriggerModifiersDown => Volatile.Read(ref _areTriggerModifiersDown);

    /// <summary>Gets the current hook installation and recovery health status.</summary>
    public KeyboardHookStatus HookStatus
    {
        get
        {
            using (_statusLock.EnterScope())
            {
                return _hookStatus;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler? StartRequested;

    /// <inheritdoc />
    public event EventHandler? PromoteToLockedRequested;

    /// <inheritdoc />
    public event EventHandler? StopRequested;

    /// <inheritdoc />
    public event EventHandler? CancelRequested;

    /// <summary>Occurs on the State dispatcher when <see cref="HookStatus"/> changes.</summary>
    public event EventHandler<KeyboardHookStatus>? HookStatusChanged;

    /// <inheritdoc />
    public void StartMonitoring(Func<bool> isRecording, Func<bool> isSessionActive)
    {
        ArgumentNullException.ThrowIfNull(isRecording);
        ArgumentNullException.ThrowIfNull(isSessionActive);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (_explicitDispatcher is null && SynchronizationContext.Current is { } currentSyncContext)
        {
            Volatile.Write(ref _capturedSyncContext, currentSyncContext);
        }

        StopMonitoringInternal(DefaultStopJoinTimeoutMs, fromProcessExit: false);

        using ManualResetEventSlim readySignal = new(false);
        HookSession session = new(isRecording, isSessionActive, readySignal);

        using (_sessionLock.EnterScope())
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            Volatile.Write(ref _activeSession, session);
            RegisterProcessExitHandlerLocked();
        }

        UpdateHookStatus(KeyboardHookState.Installing, isInstalled: false, lastWin32Error: 0, notify: false);

        Thread hookThread = new(() => RunHookThread(session))
        {
            IsBackground = true,
            Name = "Svaram.KeyboardHook",
        };
        session.Thread = hookThread;
        hookThread.Start();

        readySignal.Wait();

        if (session.StartupError != 0)
        {
            int error = session.StartupError;
            StopMonitoringInternal(DefaultStopJoinTimeoutMs, fromProcessExit: false, updateStatusToStopped: false);
            throw new Win32Exception(error, "Failed to install global keyboard hook.");
        }
    }

    /// <inheritdoc />
    public void StopMonitoring() =>
        StopMonitoringInternal(DefaultStopJoinTimeoutMs, fromProcessExit: false);

    /// <inheritdoc />
    public void ResetInteractionState()
    {
        CancelDoubleTapTimer();
        _stateMachine.ResetInteractionState();
    }

    /// <inheritdoc />
    public void BeginShortcutCapture(Action<IReadOnlyList<int>, bool> onCaptureUpdate)
    {
        ArgumentNullException.ThrowIfNull(onCaptureUpdate);
        Interlocked.Increment(ref _captureEpoch);
        Volatile.Write(ref _shortcutCaptureCallback, onCaptureUpdate);
    }

    /// <inheritdoc />
    public void EndShortcutCapture()
    {
        Volatile.Write(ref _shortcutCaptureCallback, null);
        Interlocked.Increment(ref _captureEpoch);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        StopMonitoringInternal(DefaultStopJoinTimeoutMs, fromProcessExit: false);
        ShutdownFallbackDispatcher();
    }

    internal static KeyboardHook CreateForInteractiveTesting(
        HotkeyOption selectedHotkey,
        Action<Action> stateDispatcher,
        nuint acceptedTestExtraInfo,
        TimeProvider? timeProvider = null,
        Action<KeyboardHookLogEvent>? logSink = null) =>
        new(
            new Win32KeyboardHookBackend(),
            selectedHotkey,
            stateDispatcher,
            timeProvider,
            logSink,
            acceptedTestExtraInfo);

    internal static bool TryConvertKeyEvent(
        int nCode,
        nuint wParam,
        in RawLowLevelKeyEvent rawEvent,
        DateTimeOffset timestamp,
        nuint? acceptedTestExtraInfo,
        out HotkeyKeyEvent keyEvent)
    {
        if (nCode != RawLowLevelKeyEvent.HcAction)
        {
            keyEvent = default;
            return false;
        }

        bool isKeyDown;
        switch (wParam)
        {
            case RawLowLevelKeyEvent.WmKeyDown:
            case RawLowLevelKeyEvent.WmSysKeyDown:
                isKeyDown = true;
                break;
            case RawLowLevelKeyEvent.WmKeyUp:
            case RawLowLevelKeyEvent.WmSysKeyUp:
                isKeyDown = false;
                break;
            default:
                keyEvent = default;
                return false;
        }

        int virtualKey = unchecked((int)rawEvent.VirtualKeyCode);
        int scanCode = unchecked((int)rawEvent.ScanCode);
        bool isExtended = (rawEvent.Flags & RawLowLevelKeyEvent.LlkhfExtended) != 0;
        bool hasInjectedFlag = (rawEvent.Flags & (RawLowLevelKeyEvent.LlkhfInjected | RawLowLevelKeyEvent.LlkhfLowerIlInjected)) != 0;
        bool isOwnMaskKey = rawEvent.ExtraInfo == MaskKeyExtraInfo
            || (virtualKey == VirtualKeys.MaskKey && hasInjectedFlag);
        bool isInjected = hasInjectedFlag
            && (!acceptedTestExtraInfo.HasValue || isOwnMaskKey || rawEvent.ExtraInfo != acceptedTestExtraInfo.Value);

        keyEvent = new HotkeyKeyEvent(
            VirtualKey: virtualKey,
            ScanCode: scanCode,
            IsExtended: isExtended,
            IsInjected: isInjected,
            IsKeyDown: isKeyDown,
            Timestamp: timestamp);
        return true;
    }

    internal void HandleProcessExit() =>
        StopMonitoringInternal(ProcessExitJoinTimeoutMs, fromProcessExit: true);

    private void RunHookThread(HookSession session)
    {
        try
        {
            session.ManagedThreadId = Environment.CurrentManagedThreadId;
            session.NativeThreadId = _backend.GetCurrentNativeThreadId();
            _backend.EnsureThreadMessageQueue();

            _stateMachine.Reset();
            _stateMachine.SelectedHotkey = SelectedHotkey;
            _stateMachine.CustomHotkey = CustomHotkey;
            Volatile.Write(ref _areTriggerModifiersDown, false);
            Volatile.Write(ref _reinstallPending, 0);
            ResetTickAnchor();

            SafeHookHandle? handle = _backend.InstallLowLevelHook(OnLowLevelHookEvent, out int win32Error);
            if (handle is null || handle.IsInvalid)
            {
                handle?.Dispose();
                int failureCode = win32Error != 0 ? win32Error : 1;
                session.StartupError = failureCode;
                UpdateHookStatus(KeyboardHookState.Failed, isInstalled: false, lastWin32Error: failureCode);
                EmitLog(new KeyboardHookLogEvent("hook_install_failed", StatusCode: failureCode));
                return;
            }

            session.HookHandle = handle;
            _lastWatchdogStamp = _timeProvider.GetTimestamp();
            if (_watchdogInterval != Timeout.InfiniteTimeSpan)
            {
                uint intervalMs = (uint)Math.Clamp(_watchdogInterval.TotalMilliseconds, 10.0, int.MaxValue);
                session.WatchdogTimerId = _backend.CreateWatchdogTimer(intervalMs);
            }

            UpdateHookStatus(KeyboardHookState.Installed, isInstalled: true, lastWin32Error: 0);
            EmitLog(new KeyboardHookLogEvent("hook_installed"));
        }
        finally
        {
            session.ReadySignal.Set();
        }

        if (session.StartupError != 0)
        {
            return;
        }

        try
        {
            _backend.RunMessageLoop((msg, wParam) => HandleThreadMessage(session, msg, wParam));
        }
        finally
        {
            if (session.WatchdogTimerId != 0)
            {
                _backend.DestroyWatchdogTimer(session.WatchdogTimerId);
                session.WatchdogTimerId = 0;
            }

            SafeHookHandle? activeHandle = Interlocked.Exchange(ref session.HookHandle, null);
            activeHandle?.Dispose();
            _stateMachine.Reset();
            Volatile.Write(ref _areTriggerModifiersDown, false);
        }
    }

    private bool OnLowLevelHookEvent(int nCode, nuint wParam, in RawLowLevelKeyEvent rawEvent)
    {
        HookSession? session = Volatile.Read(ref _activeSession);
        if (session is null || Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        long startStamp = _timeProvider.GetTimestamp();
        try
        {
            DateTimeOffset timestamp = ResolveEventTimestamp(rawEvent.TimeMilliseconds);
            if (!TryConvertKeyEvent(nCode, wParam, in rawEvent, timestamp, _acceptedTestExtraInfo, out HotkeyKeyEvent keyEvent))
            {
                return false;
            }

            if (Volatile.Read(ref _shortcutCaptureCallback) is { } captureCallback)
            {
                return HandleShortcutCaptureKeyEvent(keyEvent, captureCallback);
            }

            HotkeyOption desired = SelectedHotkey;
            if (_stateMachine.SelectedHotkey != desired)
            {
                _stateMachine.SelectedHotkey = desired;
            }

            CustomHotkeyBinding? desiredCustom = CustomHotkey;
            if (!Equals(_stateMachine.CustomHotkey, desiredCustom))
            {
                _stateMachine.CustomHotkey = desiredCustom;
            }

            HotkeyDecision decision;
            try
            {
                decision = _stateMachine.ProcessKeyEvent(keyEvent);
            }
            catch (Exception)
            {
                EmitLog(new KeyboardHookLogEvent("hook_callback_error"));
                return false;
            }

            if (_decisionEvaluator is not null)
            {
                decision = _decisionEvaluator(keyEvent, decision);
            }

            Volatile.Write(ref _areTriggerModifiersDown, _stateMachine.AreTriggerModifiersPressed);

            if (decision.SendMaskKey && !_backend.SendMaskKey(VirtualKeys.MaskKey, MaskKeyExtraInfo))
            {
                EmitLog(new KeyboardHookLogEvent("mask_key_failed"));
            }

            if (decision.ScheduleDoubleTapTimeout)
            {
                ScheduleDoubleTapTimer(session);
            }
            else
            {
                CancelDoubleTapTimer();
            }

            DispatchDecision(session, decision);
            return decision.Suppress;
        }
        finally
        {
            TimeSpan elapsed = _timeProvider.GetElapsedTime(startStamp);
            if (elapsed >= _slowCallbackThreshold
                && Interlocked.CompareExchange(ref _reinstallPending, 1, 0) == 0)
            {
                EmitLog(new KeyboardHookLogEvent("hook_slow_callback", DurationMs: (long)elapsed.TotalMilliseconds));
                _backend.PostThreadCustomMessage(session.NativeThreadId, WmAppReinstallHook);
            }
        }
    }

    private void HandleThreadMessage(HookSession session, uint message, nuint wParam)
    {
        _ = wParam;
        if (message == WmAppSyncHotkey)
        {
            _stateMachine.SelectedHotkey = SelectedHotkey;
            _stateMachine.CustomHotkey = CustomHotkey;
            Volatile.Write(ref _areTriggerModifiersDown, _stateMachine.AreTriggerModifiersPressed);
            return;
        }

        if (message == WmAppReinstallHook)
        {
            ReinstallHookOnThread(session, ReinstallReason.SlowCallback);
            return;
        }

        if (message == WmAppExpireDoubleTap)
        {
            HotkeyDecision expiredDecision = _stateMachine.ExpirePendingDoubleTap(_timeProvider.GetUtcNow());
            DispatchDecision(session, expiredDecision);
            return;
        }

        if (message == RawLowLevelKeyEvent.WmTimer)
        {
            TimeSpan elapsed = _timeProvider.GetElapsedTime(_lastWatchdogStamp);
            _lastWatchdogStamp = _timeProvider.GetTimestamp();

            if (HookStatus.State == KeyboardHookState.Failed)
            {
                ReinstallHookOnThread(session, ReinstallReason.FailedRetry);
            }
            else if (elapsed > _watchdogInterval + SleepDriftTolerance)
            {
                ReinstallHookOnThread(session, ReinstallReason.SleepOrStallRecovery);
            }
            else
            {
                ReinstallHookOnThread(session, ReinstallReason.WatchdogProbe);
            }
        }
    }

    private void ReinstallHookOnThread(HookSession session, ReinstallReason reason)
    {
        Volatile.Write(ref _reinstallPending, 0);

        bool wasFailed = HookStatus.State == KeyboardHookState.Failed;
        SafeHookHandle? newHandle = _backend.InstallLowLevelHook(OnLowLevelHookEvent, out int win32Error);
        SafeHookHandle? oldHandle = Interlocked.Exchange(ref session.HookHandle, newHandle is { IsInvalid: false } ? newHandle : null);

        bool wasRemovedByOs = false;
        if (oldHandle is not null)
        {
            oldHandle.Dispose();
            wasRemovedByOs = oldHandle.WasRemovedBeforeRelease;
        }

        if (newHandle is null || newHandle.IsInvalid)
        {
            newHandle?.Dispose();
            _stateMachine.Reset();
            Volatile.Write(ref _areTriggerModifiersDown, false);
            int failureCode = win32Error != 0 ? win32Error : 1;
            UpdateHookStatus(KeyboardHookState.Failed, isInstalled: false, lastWin32Error: failureCode);
            EmitLog(new KeyboardHookLogEvent("hook_install_failed", StatusCode: failureCode));
            return;
        }

        if (wasRemovedByOs)
        {
            _stateMachine.Reset();
            Volatile.Write(ref _areTriggerModifiersDown, false);
            EmitLog(new KeyboardHookLogEvent("hook_removed_detected"));
        }

        bool recovered = wasRemovedByOs || wasFailed || reason != ReinstallReason.WatchdogProbe;
        if (recovered)
        {
            int count = Interlocked.Increment(ref _reinstallCount);
            UpdateHookStatus(KeyboardHookState.Installed, isInstalled: true, lastWin32Error: 0);
            EmitLog(new KeyboardHookLogEvent("hook_reinstalled", Count: count));
        }
    }

    private void ScheduleDoubleTapTimer(HookSession session)
    {
        CancelDoubleTapTimer();
        ITimer timer = _timeProvider.CreateTimer(
            static state =>
            {
                var (hook, targetSession) = ((KeyboardHook, HookSession))state!;
                if (Volatile.Read(ref hook._disposed) == 0 && targetSession.NativeThreadId != 0)
                {
                    hook._backend.PostThreadCustomMessage(targetSession.NativeThreadId, WmAppExpireDoubleTap);
                }
            },
            (this, session),
            HotkeyStateMachine.DoubleTapWindow,
            Timeout.InfiniteTimeSpan);
        using (_doubleTapTimerLock.EnterScope())
        {
            _doubleTapTimer?.Dispose();
            _doubleTapTimer = timer;
        }
    }

    private void CancelDoubleTapTimer()
    {
        ITimer? existing;
        using (_doubleTapTimerLock.EnterScope())
        {
            existing = _doubleTapTimer;
            _doubleTapTimer = null;
        }

        existing?.Dispose();
    }

    private bool QueryEffectiveRecording()
    {
        HookSession? session = Volatile.Read(ref _activeSession);
        if (session is null)
        {
            return false;
        }

        bool hostValue = session.IsRecording();
        return Volatile.Read(ref session.CompletedLifecycleEpoch) < Volatile.Read(ref session.DispatchedLifecycleEpoch)
            ? Volatile.Read(ref session.PredictedActive)
            : hostValue;
    }

    private bool QueryEffectiveSessionActive()
    {
        HookSession? session = Volatile.Read(ref _activeSession);
        if (session is null)
        {
            return false;
        }

        bool hostValue = session.IsSessionActive();
        return Volatile.Read(ref session.CompletedLifecycleEpoch) < Volatile.Read(ref session.DispatchedLifecycleEpoch)
            ? Volatile.Read(ref session.PredictedActive)
            : hostValue;
    }

    private bool QueryEffectiveLocked()
    {
        HookSession? session = Volatile.Read(ref _activeSession);
        if (session is null)
        {
            return false;
        }

        return Volatile.Read(ref session.CompletedPromoteEpoch) < Volatile.Read(ref session.DispatchedPromoteEpoch);
    }

    private void DispatchDecision(HookSession session, HotkeyDecision decision)
    {
        if (decision.Cancel)
        {
            DispatchTrackedLifecycle(
                session,
                decision.CancelSilently ? _raiseCancelSilentAction : _raiseCancelLoudAction,
                nextActive: false);
        }

        if (decision.Stop)
        {
            DispatchTrackedLifecycle(session, _raiseStopAction, nextActive: false);
        }

        if (decision.Start)
        {
            DispatchTrackedLifecycle(session, _raiseStartAction, nextActive: true);
            if (decision.PromoteToLocked)
            {
                DispatchTrackedPromote(session, _raisePromoteAction);
            }
        }
        else if (decision.PromoteToLocked)
        {
            DispatchTrackedPromote(session, _raisePromoteAction);
        }
    }

    private void DispatchTrackedLifecycle(HookSession session, Action action, bool nextActive)
    {
        Volatile.Write(ref session.PredictedActive, nextActive);
        Interlocked.Increment(ref session.DispatchedLifecycleEpoch);
        if (!DispatchToState(() =>
            {
                try
                {
                    action();
                }
                finally
                {
                    Interlocked.Increment(ref session.CompletedLifecycleEpoch);
                }
            }))
        {
            Interlocked.Increment(ref session.CompletedLifecycleEpoch);
        }
    }

    private void DispatchTrackedPromote(HookSession session, Action action)
    {
        Interlocked.Increment(ref session.DispatchedPromoteEpoch);
        if (!DispatchToState(() =>
            {
                try
                {
                    action();
                }
                finally
                {
                    Interlocked.Increment(ref session.CompletedPromoteEpoch);
                }
            }))
        {
            Interlocked.Increment(ref session.CompletedPromoteEpoch);
        }
    }

    private bool DispatchToState(Action action)
    {
        if (_explicitDispatcher is not null)
        {
            _explicitDispatcher(action);
            return true;
        }

        SynchronizationContext? syncContext = Volatile.Read(ref _capturedSyncContext);
        if (syncContext is not null)
        {
            syncContext.Post(PostActionDelegate, action);
            return true;
        }

        if (Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        BlockingCollection<Action> queue = EnsureFallbackDispatcher();
        if (!queue.IsAddingCompleted)
        {
            try
            {
                queue.Add(action);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        return false;
    }

    private BlockingCollection<Action> EnsureFallbackDispatcher()
    {
        BlockingCollection<Action>? existing = Volatile.Read(ref _fallbackQueue);
        if (existing is not null)
        {
            return existing;
        }

        using (_dispatchLock.EnterScope())
        {
            if (_fallbackQueue is not null)
            {
                return _fallbackQueue;
            }

            BlockingCollection<Action> queue = new();
            Thread thread = new(() => RunFallbackDispatcher(queue))
            {
                IsBackground = true,
                Name = "Svaram.HotkeyDispatch",
            };
            _fallbackQueue = queue;
            _fallbackThread = thread;
            thread.Start();
            return queue;
        }
    }

    private void RunFallbackDispatcher(BlockingCollection<Action> queue)
    {
        Volatile.Write(ref _fallbackThreadManagedId, Environment.CurrentManagedThreadId);
        try
        {
            foreach (Action action in queue.GetConsumingEnumerable())
            {
                try
                {
                    action();
                }
                catch (Exception)
                {
                    EmitLog(new KeyboardHookLogEvent("hook_dispatch_error"));
                }
            }
        }
        finally
        {
            queue.Dispose();
        }
    }

    private void ShutdownFallbackDispatcher()
    {
        BlockingCollection<Action>? queue;
        Thread? thread;
        using (_dispatchLock.EnterScope())
        {
            queue = _fallbackQueue;
            thread = _fallbackThread;
            _fallbackQueue = null;
            _fallbackThread = null;
        }

        if (queue is null)
        {
            return;
        }

        queue.CompleteAdding();
        if (thread is not null && Environment.CurrentManagedThreadId != Volatile.Read(ref _fallbackThreadManagedId))
        {
            _ = thread.Join(DefaultStopJoinTimeoutMs);
        }
    }

    private void StopMonitoringInternal(int joinTimeoutMs, bool fromProcessExit, bool updateStatusToStopped = true)
    {
        HookSession? session;
        using (_sessionLock.EnterScope())
        {
            session = Volatile.Read(ref _activeSession);
            Volatile.Write(ref _activeSession, null);
            if (!fromProcessExit)
            {
                UnregisterProcessExitHandlerLocked();
            }
        }

        if (session is null)
        {
            return;
        }

        if (session.StartupError == 0 && session.NativeThreadId != 0)
        {
            _backend.PostThreadQuit(session.NativeThreadId);
        }

        if (session.Thread is { } thread && Environment.CurrentManagedThreadId != session.ManagedThreadId)
        {
            _ = thread.Join(joinTimeoutMs);
        }

        SafeHookHandle? remainingHandle = Interlocked.Exchange(ref session.HookHandle, null);
        remainingHandle?.Dispose();
        CancelDoubleTapTimer();
        Volatile.Write(ref _areTriggerModifiersDown, false);

        if (updateStatusToStopped)
        {
            UpdateHookStatus(KeyboardHookState.Stopped, isInstalled: false, lastWin32Error: 0, notify: !fromProcessExit);
            EmitLog(new KeyboardHookLogEvent("hook_uninstalled"));
        }
    }

    private void UpdateHookStatus(KeyboardHookState state, bool isInstalled, int lastWin32Error, bool notify = true)
    {
        KeyboardHookStatus snapshot = new(
            state,
            isInstalled,
            Volatile.Read(ref _reinstallCount),
            lastWin32Error,
            _timeProvider.GetUtcNow());

        bool changed;
        using (_statusLock.EnterScope())
        {
            changed = _hookStatus.State != snapshot.State
                || _hookStatus.IsInstalled != snapshot.IsInstalled
                || _hookStatus.ReinstallCount != snapshot.ReinstallCount
                || _hookStatus.LastWin32Error != snapshot.LastWin32Error;
            _hookStatus = snapshot;
        }

        if (notify && changed)
        {
            DispatchToState(() => HookStatusChanged?.Invoke(this, snapshot));
        }
    }

    private void ResetTickAnchor()
    {
        _lastRawTick = null;
        _lastResolvedTime = default;
        _lastClockSample = default;
    }

    private DateTimeOffset ResolveEventTimestamp(uint rawTickMilliseconds)
    {
        DateTimeOffset clockNow = _timeProvider.GetUtcNow();
        if (_lastRawTick is not { } previousTick)
        {
            _lastRawTick = rawTickMilliseconds;
            _lastResolvedTime = clockNow;
            _lastClockSample = clockNow;
            return _lastResolvedTime;
        }

        if ((clockNow - _lastClockSample).Duration() > TickReanchorThreshold)
        {
            _lastRawTick = rawTickMilliseconds;
            _lastResolvedTime = clockNow;
            _lastClockSample = clockNow;
            return _lastResolvedTime;
        }

        uint tickDelta = unchecked(rawTickMilliseconds - previousTick);
        if (tickDelta != 0)
        {
            int signedDelta = unchecked((int)tickDelta);
            _lastRawTick = rawTickMilliseconds;
            _lastResolvedTime = _lastResolvedTime.AddMilliseconds(signedDelta);
            _lastClockSample = clockNow;
            return _lastResolvedTime;
        }

        TimeSpan clockDelta = clockNow - _lastClockSample;
        if (clockDelta != TimeSpan.Zero)
        {
            _lastResolvedTime += clockDelta;
            _lastClockSample = clockNow;
        }

        return _lastResolvedTime;
    }

    private bool HandleShortcutCaptureKeyEvent(HotkeyKeyEvent keyEvent, Action<IReadOnlyList<int>, bool> captureCallback)
    {
        long epoch = Interlocked.Read(ref _captureEpoch);
        if (_hookCaptureEpoch != epoch)
        {
            _captureKeysDown.Clear();
            _hookCaptureEpoch = epoch;
        }

        if (keyEvent.IsInjected)
        {
            return false;
        }

        if (keyEvent.VirtualKey == VirtualKeys.LeftControl
            && keyEvent.ScanCode == VirtualKeys.AltGrSyntheticLeftControlScanCode)
        {
            return false;
        }

        int normalizedVk = HotkeyKeyCatalog.NormalizeVirtualKey(keyEvent.VirtualKey, keyEvent.ScanCode, keyEvent.IsExtended);
        if (normalizedVk <= 0 || normalizedVk == VirtualKeys.MaskKey || normalizedVk == 0xE7)
        {
            return false;
        }

        if (keyEvent.IsKeyDown)
        {
            if (normalizedVk == HotkeyKeyCatalog.Escape)
            {
                _captureKeysDown.Clear();
                DispatchToState(() => captureCallback([HotkeyKeyCatalog.Escape], false));
                return true;
            }

            if (_captureKeysDown.Add(normalizedVk))
            {
                int[] snapshot = HotkeyKeyCatalog.SortCanonical(_captureKeysDown);
                DispatchToState(() => captureCallback(snapshot, false));
            }

            return true;
        }

        if (_captureKeysDown.Contains(normalizedVk))
        {
            int[] releaseSnapshot = HotkeyKeyCatalog.SortCanonical(_captureKeysDown);
            _captureKeysDown.Remove(normalizedVk);
            DispatchToState(() => captureCallback(releaseSnapshot, true));
        }

        return true;
    }

    private void EmitLog(KeyboardHookLogEvent logEvent) => _logSink?.Invoke(logEvent);

    private void RegisterProcessExitHandlerLocked()
    {
        if (!_processExitRegistered)
        {
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            _processExitRegistered = true;
        }
    }

    private void UnregisterProcessExitHandlerLocked()
    {
        if (_processExitRegistered)
        {
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            _processExitRegistered = false;
        }
    }

    private void OnProcessExit(object? sender, EventArgs e) => HandleProcessExit();

    private enum ReinstallReason
    {
        WatchdogProbe,
        SlowCallback,
        SleepOrStallRecovery,
        FailedRetry,
    }

    private sealed class HookSession(
        Func<bool> isRecording,
        Func<bool> isSessionActive,
        ManualResetEventSlim readySignal)
    {
        public Func<bool> IsRecording { get; } = isRecording;
        public Func<bool> IsSessionActive { get; } = isSessionActive;
        public ManualResetEventSlim ReadySignal { get; } = readySignal;
        public Thread? Thread { get; set; }
        public int ManagedThreadId { get; set; }
        public uint NativeThreadId { get; set; }
        public int StartupError { get; set; }
        public nuint WatchdogTimerId { get; set; }
        public SafeHookHandle? HookHandle;
        public long DispatchedLifecycleEpoch;
        public long CompletedLifecycleEpoch;
        public long DispatchedPromoteEpoch;
        public long CompletedPromoteEpoch;
        public bool PredictedActive;
    }
}
