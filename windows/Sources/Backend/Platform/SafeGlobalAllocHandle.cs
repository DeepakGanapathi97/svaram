using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Svaram.Platform;

/// <summary>Owns a Win32 GlobalAlloc handle until clipboard ownership transfer or disposal.</summary>
internal sealed unsafe class SafeGlobalAllocHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeGlobalAllocHandle(HGLOBAL handle)
        : base(ownsHandle: true)
    {
        SetHandle((nint)handle.Value);
    }

    public HGLOBAL AsHGlobal() => new((void*)handle);

    public void ReleaseOwnership() => SetHandleAsInvalid();

    protected override bool ReleaseHandle()
    {
        HGLOBAL remaining = PInvoke.GlobalFree(new HGLOBAL((void*)handle));
        return remaining.Value is null;
    }
}
