using System.Collections.Concurrent;

namespace Svaram.Platform.Tests;

internal sealed class FakeKeyboardHookBackend : IKeyboardHookBackend, IDisposable
{
    private readonly Lock _sync = new();
    private readonly BlockingCollection<LoopCommand> _queue = new();
    private readonly Queue<int> _installErrors = new();
    private readonly List<(ushort VirtualKey, nuint ExtraInfo)> _sentMaskKeys = [];
    private readonly List<FakeHookRecord> _hooks = [];

    private HookMessageHandler? _currentHandler;
    private uint _nextThreadId = 1000;
    private int _nextHookHandle = 100;
    private nuint _nextTimerId = 1;
    private uint _loopThreadId;
    private int _loopManagedThreadId;

    public int InstallCallCount
    {
        get
        {
            lock (_sync)
            {
                return _hooks.Count;
            }
        }
    }

    public int ActiveHookCount
    {
        get
        {
            lock (_sync)
            {
                return _hooks.Count(h => !h.IsDisposed);
            }
        }
    }

    public int LoopManagedThreadId => Volatile.Read(ref _loopManagedThreadId);

    public bool SendMaskKeyResult { get; set; } = true;

    public bool EchoMaskKeyBackToHook { get; set; } = true;

    public IReadOnlyList<(ushort VirtualKey, nuint ExtraInfo)> SentMaskKeys
    {
        get
        {
            lock (_sync)
            {
                return [.. _sentMaskKeys];
            }
        }
    }

    public Action? OnSendMaskKey { get; set; }

    public int ActiveTimerCount
    {
        get
        {
            lock (_sync)
            {
                return _activeTimers.Count;
            }
        }
    }

    private readonly HashSet<nuint> _activeTimers = [];

    public void QueueInstallFailure(int win32Error)
    {
        lock (_sync)
        {
            _installErrors.Enqueue(win32Error);
        }
    }

    public void SimulateSystemRemovedCurrentHook()
    {
        lock (_sync)
        {
            FakeHookRecord? current = _hooks.LastOrDefault(h => !h.IsDisposed);
            if (current is not null)
            {
                current.RemovedBySystem = true;
            }
        }
    }

    public uint GetCurrentNativeThreadId()
    {
        if (Volatile.Read(ref _loopThreadId) == 0)
        {
            uint assigned = Interlocked.Increment(ref _nextThreadId);
            Volatile.Write(ref _loopThreadId, assigned);
        }

        return Volatile.Read(ref _loopThreadId);
    }

    public void EnsureThreadMessageQueue()
    {
        Volatile.Write(ref _loopManagedThreadId, Environment.CurrentManagedThreadId);
    }

    public SafeHookHandle? InstallLowLevelHook(HookMessageHandler handler, out int win32Error)
    {
        lock (_sync)
        {
            if (_installErrors.Count > 0)
            {
                win32Error = _installErrors.Dequeue();
                return null;
            }

            _currentHandler = handler;
            nint rawHandle = Interlocked.Increment(ref _nextHookHandle);
            FakeHookRecord record = new(rawHandle);
            _hooks.Add(record);
            win32Error = 0;

            return new SafeHookHandle(rawHandle, _ =>
            {
                lock (_sync)
                {
                    record.IsDisposed = true;
                    return record.RemovedBySystem
                        ? (false, RawLowLevelKeyEvent.ErrorInvalidHookHandle)
                        : (true, 0);
                }
            });
        }
    }

    public bool SendMaskKey(ushort virtualKey, nuint extraInfo)
    {
        lock (_sync)
        {
            _sentMaskKeys.Add((virtualKey, extraInfo));
        }

        OnSendMaskKey?.Invoke();

        if (!SendMaskKeyResult)
        {
            return false;
        }

        if (EchoMaskKeyBackToHook)
        {
            HookMessageHandler? handler;
            lock (_sync)
            {
                handler = _currentHandler;
            }

            if (handler is not null)
            {
                RawLowLevelKeyEvent maskDown = new(
                    virtualKey,
                    0,
                    RawLowLevelKeyEvent.LlkhfInjected,
                    0,
                    extraInfo);
                handler(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyDown, in maskDown);

                RawLowLevelKeyEvent maskUp = new(
                    virtualKey,
                    0,
                    RawLowLevelKeyEvent.LlkhfInjected | RawLowLevelKeyEvent.LlkhfUp,
                    0,
                    extraInfo);
                handler(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyUp, in maskUp);
            }
        }

        return true;
    }

    public nuint CreateWatchdogTimer(uint intervalMilliseconds)
    {
        _ = intervalMilliseconds;
        lock (_sync)
        {
            nuint id = _nextTimerId++;
            _activeTimers.Add(id);
            return id;
        }
    }

    public bool DestroyWatchdogTimer(nuint timerId)
    {
        lock (_sync)
        {
            return _activeTimers.Remove(timerId);
        }
    }

    public bool PostThreadCustomMessage(uint threadId, uint message)
    {
        if (threadId == 0 || _queue.IsAddingCompleted)
        {
            return false;
        }

        try
        {
            _queue.Add(new LoopCommand(LoopCommandKind.ThreadMessage, 0, message, 0, default, null));
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public bool PostThreadQuit(uint threadId)
    {
        if (threadId == 0 || _queue.IsAddingCompleted)
        {
            return false;
        }

        try
        {
            _queue.Add(new LoopCommand(LoopCommandKind.Quit, 0, RawLowLevelKeyEvent.WmQuit, 0, default, null));
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public int RunMessageLoop(Action<uint, nuint> onThreadMessage)
    {
        ArgumentNullException.ThrowIfNull(onThreadMessage);
        foreach (LoopCommand cmd in _queue.GetConsumingEnumerable())
        {
            switch (cmd.Kind)
            {
                case LoopCommandKind.Quit:
                    return 0;

                case LoopCommandKind.ThreadMessage:
                    onThreadMessage(cmd.Message, cmd.TimerWParam);
                    cmd.Completion?.SetResult(false);
                    break;

                case LoopCommandKind.KeyEvent:
                    bool suppressed = false;
                    HookMessageHandler? handler;
                    bool active;
                    lock (_sync)
                    {
                        handler = _currentHandler;
                        FakeHookRecord? latest = _hooks.LastOrDefault(h => !h.IsDisposed);
                        active = latest is not null && !latest.RemovedBySystem;
                    }

                    if (handler is not null && active)
                    {
                        RawLowLevelKeyEvent ev = cmd.KeyEvent;
                        suppressed = handler(cmd.NCode, cmd.Message, in ev);
                    }

                    cmd.Completion?.SetResult(suppressed);
                    break;
            }
        }

        return 0;
    }

    public Task<bool> DispatchKeyOnHookThreadAsync(
        int nCode,
        uint wParam,
        RawLowLevelKeyEvent keyEvent,
        CancellationToken cancellationToken = default)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(new LoopCommand(LoopCommandKind.KeyEvent, nCode, wParam, 0, keyEvent, tcs), cancellationToken);
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
    }

    public Task TriggerWatchdogTimerOnHookThreadAsync(CancellationToken cancellationToken = default)
    {
        nuint timerId;
        lock (_sync)
        {
            timerId = _activeTimers.FirstOrDefault();
        }

        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(new LoopCommand(LoopCommandKind.ThreadMessage, 0, RawLowLevelKeyEvent.WmTimer, timerId, default, tcs), cancellationToken);
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
    }

    public Task FlushHookThreadAsync(CancellationToken cancellationToken = default)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(new LoopCommand(LoopCommandKind.ThreadMessage, 0, 0, 0, default, tcs), cancellationToken);
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
    }

    public IReadOnlyList<nint> InstalledHookHandles
    {
        get
        {
            lock (_sync)
            {
                return _hooks.Select(h => h.Handle).ToArray();
            }
        }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _queue.Dispose();
    }

    private sealed class FakeHookRecord(nint handle)
    {
        public nint Handle { get; } = handle;
        public bool IsDisposed { get; set; }
        public bool RemovedBySystem { get; set; }
    }

    private enum LoopCommandKind
    {
        KeyEvent,
        ThreadMessage,
        Quit,
    }

    private sealed record LoopCommand(
        LoopCommandKind Kind,
        int NCode,
        uint Message,
        nuint TimerWParam,
        RawLowLevelKeyEvent KeyEvent,
        TaskCompletionSource<bool>? Completion);
}
