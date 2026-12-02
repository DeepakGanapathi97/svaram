namespace Svaram.Stores;

/// <summary>Default no-op <see cref="IFileSystemHooks"/> used in production.</summary>
internal sealed class NoOpFileSystemHooks : IFileSystemHooks
{
    public static NoOpFileSystemHooks Instance { get; } = new();

    private NoOpFileSystemHooks()
    {
    }

    public Task OnAfterDiskReadAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task OnBeforeAtomicWriteAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
