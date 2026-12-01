namespace Svaram.State;

/// <summary>Marshals property updates and UI callbacks onto the application UI thread.</summary>
public interface IUiDispatcher
{
    /// <summary>Gets a value indicating whether the caller is currently executing on the UI thread.</summary>
    bool HasThreadAccess { get; }

    /// <summary>Posts an action to execute on the UI thread, running inline when already on the UI thread.</summary>
    void Enqueue(Action action);

    /// <summary>Executes an action on the UI thread asynchronously and completes once it finishes.</summary>
    Task InvokeAsync(Action action, CancellationToken cancellationToken = default);
}
