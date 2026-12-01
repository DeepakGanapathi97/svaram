namespace Svaram.State;

/// <summary>Executes UI-dispatched actions synchronously inline with thread serialization for tests and headless hosts.</summary>
public sealed class InlineUiDispatcher : IUiDispatcher
{
    private readonly Lock _gate = new();

    /// <inheritdoc />
    public bool HasThreadAccess => true;

    /// <inheritdoc />
    public void Enqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        using (_gate.EnterScope())
        {
            action();
        }
    }

    /// <inheritdoc />
    public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();
        using (_gate.EnterScope())
        {
            action();
        }

        return Task.CompletedTask;
    }
}
