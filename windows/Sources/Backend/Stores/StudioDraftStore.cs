namespace Svaram.Stores;

/// <summary>Persists Studio's plain-text draft atomically and removes the file when cleared.</summary>
public sealed class StudioDraftStore : IDisposable
{
    private readonly IStoragePaths _paths;
    private readonly TimeProvider _timeProvider;
    private readonly IoGate _ioGate = new();
    private bool _disposed;

    /// <summary>Initializes a Studio draft store with injected storage paths and clock.</summary>
    public StudioDraftStore(IStoragePaths paths, TimeProvider timeProvider)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Loads the saved Studio draft text or returns empty when missing or corrupt.</summary>
    // macOS: StudioDraftStore.load
    public async Task<string> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            return await AtomicFile.ReadTextOrEmptyAsync(
                _paths.StudioDraftFilePath,
                _timeProvider,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Exit();
        }
    }

    /// <summary>Saves non-empty draft text atomically or deletes the draft file when empty.</summary>
    // macOS: StudioDraftStore.save
    public async Task SaveAsync(string? text, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            if (string.IsNullOrEmpty(text))
            {
                AtomicFile.DeleteIfExists(_paths.StudioDraftFilePath);
                return;
            }

            await AtomicFile.WriteTextAsync(_paths.StudioDraftFilePath, text, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Exit();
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
        _ioGate.Dispose();
    }
}
