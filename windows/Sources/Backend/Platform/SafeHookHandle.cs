using Microsoft.Win32.SafeHandles;

namespace Svaram.Platform;

internal sealed class SafeHookHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private readonly Func<nint, (bool Success, int Win32Error)> _releaseAction;
    private readonly object? _pinnedCallback;
    private int _wasRemovedBeforeRelease;

    public SafeHookHandle(
        nint existingHandle,
        Func<nint, (bool Success, int Win32Error)> releaseAction,
        object? pinnedCallback = null)
        : base(ownsHandle: true)
    {
        _releaseAction = releaseAction ?? throw new ArgumentNullException(nameof(releaseAction));
        _pinnedCallback = pinnedCallback;
        SetHandle(existingHandle);
    }

    public bool WasRemovedBeforeRelease => Volatile.Read(ref _wasRemovedBeforeRelease) != 0;

    protected override bool ReleaseHandle()
    {
        (bool success, int win32Error) = _releaseAction(handle);
        if (!success && win32Error == RawLowLevelKeyEvent.ErrorInvalidHookHandle)
        {
            Volatile.Write(ref _wasRemovedBeforeRelease, 1);
        }

        // Prevent GC from collecting the pinned HOOKPROC delegate prior to unhook completion.
        GC.KeepAlive(_pinnedCallback);
        return true;
    }
}
