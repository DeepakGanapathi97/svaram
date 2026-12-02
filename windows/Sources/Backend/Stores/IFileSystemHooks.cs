namespace Svaram.Stores;

/// <summary>Internal seam for injecting asynchronous hooks around disk reads and atomic writes in tests.</summary>
internal interface IFileSystemHooks
{
    /// <summary>Runs immediately after reading settings JSON from disk and before merging into memory.</summary>
    Task OnAfterDiskReadAsync(CancellationToken cancellationToken);

    /// <summary>Runs immediately before serializing and atomically writing settings JSON to disk.</summary>
    Task OnBeforeAtomicWriteAsync(CancellationToken cancellationToken);
}
