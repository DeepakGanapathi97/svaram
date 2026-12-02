namespace Svaram.Stores;

/// <summary>Serializes asynchronous disk I/O and defers semaphore disposal until active operations complete.</summary>
internal sealed class IoGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private int _activeCount;
    private int _disposed;
    private int _semaphoreDisposed;

    internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    internal bool IsIdle => Volatile.Read(ref _activeCount) == 0;

    internal async ValueTask EnterAsync(object owner, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _activeCount);
        try
        {
            ObjectDisposedException.ThrowIf(IsDisposed, owner);

            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            ExitCountOnly();
            throw;
        }
    }

    internal void Exit()
    {
        _semaphore.Release();
        ExitCountOnly();
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _disposed, 1);
        TryDisposeSemaphore();
    }

    private void ExitCountOnly()
    {
        Interlocked.Decrement(ref _activeCount);
        TryDisposeSemaphore();
    }

    private void TryDisposeSemaphore()
    {
        if (IsDisposed
            && Volatile.Read(ref _activeCount) == 0
            && Interlocked.Exchange(ref _semaphoreDisposed, 1) == 0)
        {
            _semaphore.Dispose();
        }
    }
}
