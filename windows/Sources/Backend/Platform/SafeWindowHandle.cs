using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Svaram.Platform;

/// <summary>Owns a Win32 HWND handle and destroys it on disposal.</summary>
internal sealed unsafe class SafeWindowHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeWindowHandle(HWND handle)
        : base(ownsHandle: true)
    {
        SetHandle((nint)handle.Value);
    }

    public HWND AsHwnd() => new((void*)handle);

    protected override bool ReleaseHandle() =>
        PInvoke.DestroyWindow(new HWND((void*)handle));
}
