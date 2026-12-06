using System.ComponentModel;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Implements <see cref="IClipboard"/> using Win32 clipboard transactions with busy retries and privacy flags.</summary>
public sealed class WindowsClipboard : IClipboard, IDisposable
{
    private readonly IClipboardInterop _interop;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    /// <summary>Initializes a new <see cref="WindowsClipboard"/> using real Win32 clipboard APIs.</summary>
    public WindowsClipboard(TimeProvider? timeProvider = null)
        : this(new Win32ClipboardInterop(), timeProvider)
    {
    }

    internal WindowsClipboard(IClipboardInterop interop, TimeProvider? timeProvider = null)
    {
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public uint GetSequenceNumber() => _interop.GetClipboardSequenceNumber();

    /// <inheritdoc />
    public async Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ClipboardTransaction.ExecuteAsync(
                _interop,
                forWrite: false,
                static tx => tx.CaptureSnapshot(),
                _timeProvider,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _ = await ClipboardTransaction.ExecuteAsync(
                _interop,
                forWrite: true,
                tx => tx.WriteText(text, excludeFromHistory),
                _timeProvider,
                cancellationToken).ConfigureAwait(false);

            // Windows synthesizes legacy text/locale formats and finalizes the clipboard sequence
            // number during CloseClipboard() when the transaction disposes, not inside WriteText().
            return _interop.GetClipboardSequenceNumber();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        if (snapshot.IsEmpty)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            try
            {
                return await ClipboardTransaction.ExecuteAsync(
                    _interop,
                    forWrite: true,
                    tx => tx.RestoreSnapshot(snapshot),
                    _timeProvider,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Win32Exception)
            {
                return false;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Releases synchronization resources owned by this clipboard wrapper.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
    }
}
