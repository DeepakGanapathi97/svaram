using Microsoft.UI.Dispatching;
using Svaram.State;

namespace Svaram.App;

/// <summary>Marshals <see cref="AppState"/> callbacks and notifications onto WinUI 3's <see cref="DispatcherQueue"/>.</summary>
public sealed class WinUiDispatcher : IUiDispatcher
{
    private readonly DispatcherQueue _queue;

    /// <summary>Initializes a new <see cref="WinUiDispatcher"/> bound to <paramref name="queue"/>.</summary>
    public WinUiDispatcher(DispatcherQueue queue)
    {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
    }

    /// <inheritdoc />
    public bool HasThreadAccess => _queue.HasThreadAccess;

    /// <summary>Attempts to enqueue <paramref name="action"/> onto the UI thread, returning <see langword="false"/> if the queue is shut down.</summary>
    internal bool TryEnqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _queue.TryEnqueue(() => action());
    }

    /// <inheritdoc />
    public void Enqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_queue.HasThreadAccess)
        {
            action();
            return;
        }

        _ = _queue.TryEnqueue(() => action());
    }

    /// <inheritdoc />
    public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        if (_queue.HasThreadAccess)
        {
            action();
            return Task.CompletedTask;
        }

        TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool enqueued = _queue.TryEnqueue(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                tcs.TrySetCanceled(cancellationToken);
                return;
            }

            try
            {
                action();
                tcs.TrySetResult();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        if (!enqueued)
        {
            tcs.TrySetCanceled(cancellationToken);
        }

        return tcs.Task;
    }
}
