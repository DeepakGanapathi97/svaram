using System.Security.Cryptography;
using System.Text;

namespace Svaram.Platform;

/// <summary>
/// Enforces single-instance desktop execution using a per-instance named <see cref="Mutex"/>
/// and signals the running window to activate when a second launch occurs.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private readonly CancellationTokenSource _disposeCts = new();
    private Thread? _listenerThread;
    private bool _disposed;

    private SingleInstanceGuard(Mutex mutex, EventWaitHandle activateEvent, bool isPrimaryInstance)
    {
        _mutex = mutex;
        _activateEvent = activateEvent;
        IsPrimaryInstance = isPrimaryInstance;
    }

    /// <summary>Gets whether this process holds the primary single-instance lock.</summary>
    public bool IsPrimaryInstance { get; }

    /// <summary>Occurs on a background waiter thread when a secondary launch signals activation.</summary>
    public event EventHandler? SecondInstanceActivated;

    /// <summary>Attempts to acquire the single-instance lock for <paramref name="instanceKey"/>.</summary>
    public static SingleInstanceGuard Acquire(string instanceKey = "Svaram.Desktop")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceKey);
        string suffix = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(instanceKey)))[..16];
        string mutexName = $"Local\\Svaram.SingleInstance.{suffix}";
        string eventName = $"Local\\Svaram.Activate.{suffix}";

        Mutex mutex = new(initiallyOwned: true, mutexName, out bool createdNew);
        EventWaitHandle activateEvent = new(initialState: false, EventResetMode.AutoReset, eventName);
        SingleInstanceGuard guard = new(mutex, activateEvent, createdNew);
        if (createdNew)
        {
            guard.StartListener();
        }

        return guard;
    }

    /// <summary>Signals the active primary instance to bring its hub window forward.</summary>
    public void SignalPrimaryInstance()
    {
        if (!_disposed)
        {
            try
            {
                _activateEvent.Set();
            }
            catch
            {
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _disposeCts.Cancel();
            _activateEvent.Set();
        }
        catch
        {
        }

        if (_listenerThread is not null && Environment.CurrentManagedThreadId != _listenerThread.ManagedThreadId)
        {
            _listenerThread.Join(TimeSpan.FromSeconds(1));
        }

        if (IsPrimaryInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch
            {
            }
        }

        _activateEvent.Dispose();
        _mutex.Dispose();
        _disposeCts.Dispose();
    }

    private void StartListener()
    {
        _listenerThread = new Thread(ListenLoop)
        {
            IsBackground = true,
            Name = "Svaram.SingleInstanceListener",
        };
        _listenerThread.Start();
    }

    private void ListenLoop()
    {
        WaitHandle[] handles = [_disposeCts.Token.WaitHandle, _activateEvent];
        while (!_disposeCts.IsCancellationRequested)
        {
            int signaled;
            try
            {
                signaled = WaitHandle.WaitAny(handles);
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            if (signaled != 1 || _disposeCts.IsCancellationRequested)
            {
                break;
            }

            try
            {
                SecondInstanceActivated?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
            }
        }
    }
}
