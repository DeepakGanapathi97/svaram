using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;

namespace Svaram.Platform;

internal interface IClipboardInterop
{
    uint GetClipboardSequenceNumber();

    uint RegisterClipboardFormat(string formatName);

    nint CreateMessageOnlyOwnerWindow();

    void DestroyWindow(nint hwnd);

    bool OpenClipboard(nint ownerHwnd, out int lastError);

    void CloseClipboard();

    bool EmptyClipboard();

    IReadOnlyList<uint> EnumerateFormats();

    byte[]? ReadFormatData(uint formatId, int maxBytes);

    bool WriteFormatData(uint formatId, ReadOnlySpan<byte> data);
}

internal sealed unsafe class Win32ClipboardInterop : IClipboardInterop
{
    public uint GetClipboardSequenceNumber() => PInvoke.GetClipboardSequenceNumber();

    public uint RegisterClipboardFormat(string formatName) => PInvoke.RegisterClipboardFormat(formatName);

    public nint CreateMessageOnlyOwnerWindow()
    {
        HWND hwnd = PInvoke.CreateWindowEx(
            dwExStyle: 0,
            lpClassName: "STATIC",
            lpWindowName: null,
            dwStyle: 0,
            X: 0,
            Y: 0,
            nWidth: 0,
            nHeight: 0,
            hWndParent: new HWND((void*)(-3)), // HWND_MESSAGE
            hMenu: null,
            hInstance: null,
            lpParam: null);
        return (nint)hwnd.Value;
    }

    public void DestroyWindow(nint hwnd)
    {
        if (hwnd != 0)
        {
            using SafeWindowHandle windowHandle = new(new HWND((void*)hwnd));
        }
    }

    public bool OpenClipboard(nint ownerHwnd, out int lastError)
    {
        bool opened = PInvoke.OpenClipboard(new HWND((void*)ownerHwnd));
        lastError = opened ? 0 : Marshal.GetLastWin32Error();
        return opened;
    }

    public void CloseClipboard() => _ = PInvoke.CloseClipboard();

    public bool EmptyClipboard() => PInvoke.EmptyClipboard();

    public IReadOnlyList<uint> EnumerateFormats()
    {
        List<uint> formats = [];
        uint current = 0;
        while (true)
        {
            current = PInvoke.EnumClipboardFormats(current);
            if (current == 0)
            {
                break;
            }

            formats.Add(current);
        }

        return formats;
    }

    public byte[]? ReadFormatData(uint formatId, int maxBytes)
    {
        HANDLE handle = PInvoke.GetClipboardData(formatId);
        if (handle.Value is null)
        {
            return null;
        }

        HGLOBAL hGlobal = new(handle.Value);
        nuint nativeSize = PInvoke.GlobalSize(hGlobal);
        if (nativeSize == 0 || nativeSize > (nuint)maxBytes)
        {
            return null;
        }

        int byteCount = checked((int)nativeSize);
        void* lockedPtr = PInvoke.GlobalLock(hGlobal);
        if (lockedPtr is null)
        {
            return null;
        }

        try
        {
            byte[] copy = new byte[byteCount];
            new ReadOnlySpan<byte>(lockedPtr, byteCount).CopyTo(copy);
            return copy;
        }
        finally
        {
            _ = PInvoke.GlobalUnlock(hGlobal);
        }
    }

    public bool WriteFormatData(uint formatId, ReadOnlySpan<byte> data)
    {
        int allocSize = Math.Max(1, data.Length);
        using SafeGlobalAllocHandle hGlobal = new(PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)allocSize));
        if (hGlobal.IsInvalid)
        {
            return false;
        }

        bool refAdded = false;
        hGlobal.DangerousAddRef(ref refAdded);
        try
        {
            HGLOBAL raw = hGlobal.AsHGlobal();
            void* lockedPtr = PInvoke.GlobalLock(raw);
            if (lockedPtr is null)
            {
                return false;
            }

            try
            {
                Span<byte> dest = new(lockedPtr, allocSize);
                if (data.IsEmpty)
                {
                    dest.Clear();
                }
                else
                {
                    data.CopyTo(dest);
                }
            }
            finally
            {
                _ = PInvoke.GlobalUnlock(raw);
            }

            HANDLE setResult = PInvoke.SetClipboardData(formatId, new HANDLE(raw.Value));
            if (setResult.Value is null)
            {
                return false;
            }

            // Windows clipboard now owns the HGLOBAL; prevent SafeHandle from calling GlobalFree.
            hGlobal.ReleaseOwnership();
            return true;
        }
        finally
        {
            if (refAdded)
            {
                hGlobal.DangerousRelease();
            }
        }
    }
}
