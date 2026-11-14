using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Svaram.Core.Services;
using Windows.Win32;

namespace Svaram.Platform.Insertion;

[SupportedOSPlatform("windows6.0.6000")]
public sealed class ClipboardTransaction : IClipboardService
{
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;
    private const uint GmemZeroInit = 0x0040;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetClipboardData(uint uFormat, nint hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint GetClipboardData(uint uFormat);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterClipboardFormatW(string lpszFormat);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalFree(nint hMem);

    public sealed record ClipboardSnapshot(string? Text, uint SequenceNumber);

    public void SetText(string text)
    {
        TrySetPrivateText(text, out _);
    }

    public string? GetText() => CaptureSnapshot().Text;

    public ClipboardSnapshot CaptureSnapshot()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new ClipboardSnapshot(null, 0);
        }

        uint seq = PInvoke.GetClipboardSequenceNumber();
        if (!IsClipboardFormatAvailable(CfUnicodeText) || !TryOpenClipboardWithRetry())
        {
            return new ClipboardSnapshot(null, seq);
        }

        try
        {
            nint handle = GetClipboardData(CfUnicodeText);
            if (handle == 0)
            {
                return new ClipboardSnapshot(null, seq);
            }

            nint ptr = GlobalLock(handle);
            if (ptr == 0)
            {
                return new ClipboardSnapshot(null, seq);
            }

            try
            {
                return new ClipboardSnapshot(Marshal.PtrToStringUni(ptr), seq);
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    public bool TrySetPrivateText(string text, out uint sequenceAfterSet)
    {
        sequenceAfterSet = 0;
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return true;
        }

        if (!TryOpenClipboardWithRetry())
        {
            return false;
        }

        try
        {
            EmptyClipboard();

            byte[] unicodeBytes = Encoding.Unicode.GetBytes((text ?? string.Empty) + "\0");
            if (!WriteHGlobalFormat(CfUnicodeText, unicodeBytes))
            {
                return false;
            }

            // Exclude dictation from Windows Clipboard History (Win+V), Cloud Sync, and Clipboard monitors
            byte[] dwordZero = [0, 0, 0, 0];
            uint fmtExcludeMonitor = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");
            if (fmtExcludeMonitor != 0)
            {
                WriteHGlobalFormat(fmtExcludeMonitor, dwordZero);
            }

            uint fmtHistory = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
            if (fmtHistory != 0)
            {
                WriteHGlobalFormat(fmtHistory, dwordZero);
            }

            uint fmtCloud = RegisterClipboardFormatW("CanUploadToCloudClipboard");
            if (fmtCloud != 0)
            {
                WriteHGlobalFormat(fmtCloud, dwordZero);
            }
        }
        finally
        {
            CloseClipboard();
        }

        // Capture post-close clipboard sequence number so external viewer notifications don't skew delta checks
        sequenceAfterSet = PInvoke.GetClipboardSequenceNumber();
        return true;
    }

    public bool TryRestoreIfUnchanged(ClipboardSnapshot previous, uint sequenceAfterPaste)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return true;
        }

        // BUG-16 parity: if user copied something new since our temporary write, do NOT clobber their clipboard!
        uint currentSeq = PInvoke.GetClipboardSequenceNumber();
        if (sequenceAfterPaste != 0 && currentSeq != sequenceAfterPaste)
        {
            return false;
        }

        if (!TryOpenClipboardWithRetry())
        {
            return false;
        }

        try
        {
            EmptyClipboard();
            if (!string.IsNullOrEmpty(previous.Text))
            {
                byte[] unicodeBytes = Encoding.Unicode.GetBytes(previous.Text + "\0");
                return WriteHGlobalFormat(CfUnicodeText, unicodeBytes);
            }
            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static bool TryOpenClipboardWithRetry(int attempts = 6, int delayMs = 10)
    {
        for (int i = 0; i < attempts; i++)
        {
            if (OpenClipboard(0))
            {
                return true;
            }
            if (i + 1 < attempts)
            {
                Thread.Sleep(delayMs);
            }
        }
        return false;
    }

    private static bool WriteHGlobalFormat(uint format, byte[] payload)
    {
        nint hGlobal = GlobalAlloc(GmemMoveable | GmemZeroInit, (nuint)payload.Length);
        if (hGlobal == 0)
        {
            return false;
        }

        nint locked = GlobalLock(hGlobal);
        if (locked == 0)
        {
            GlobalFree(hGlobal);
            return false;
        }

        try
        {
            Marshal.Copy(payload, 0, locked, payload.Length);
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }

        if (SetClipboardData(format, hGlobal) == 0)
        {
            GlobalFree(hGlobal);
            return false;
        }

        // System owns hGlobal after successful SetClipboardData
        return true;
    }
}
