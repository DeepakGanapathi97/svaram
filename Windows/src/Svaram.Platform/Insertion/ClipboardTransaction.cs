// Windows/src/Svaram.Platform/Insertion/ClipboardTransaction.cs
// Secure transient clipboard transactions excluding dictations from Windows Win+V history and restoring snapshots

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Svaram.Platform.Insertion;

public sealed record ClipboardSnapshot(
    Dictionary<uint, byte[]> SavedData
);

public static class ClipboardTransaction
{
    private const uint CF_TEXT = 1;
    private const uint CF_BITMAP = 2;
    private const uint CF_UNICODETEXT = 13;
    private const uint CF_HDROP = 15;

    private static uint _formatCanIncludeInClipboardHistory;
    private static uint _formatCanUploadToCloudClipboard;
    private static uint _formatClipboardViewerIgnore;

    static ClipboardTransaction()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                _formatCanIncludeInClipboardHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");
                _formatCanUploadToCloudClipboard = RegisterClipboardFormat("CanUploadToCloudClipboard");
                _formatClipboardViewerIgnore = RegisterClipboardFormat("Clipboard Viewer Ignore");
            }
            catch
            {
                // Best effort format registration
            }
        }
    }

    public static ClipboardSnapshot TakeSnapshot()
    {
        var saved = new Dictionary<uint, byte[]>();
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new ClipboardSnapshot(saved);
        }

        if (OpenClipboardWithRetry(500))
        {
            try
            {
                uint format = 0;
                while ((format = EnumClipboardFormats(format)) != 0)
                {
                    // Only snapshot common standard text/data formats
                    if (format is CF_UNICODETEXT or CF_TEXT)
                    {
                        IntPtr hData = GetClipboardData(format);
                        if (hData != IntPtr.Zero)
                        {
                            IntPtr ptr = GlobalLock(hData);
                            if (ptr != IntPtr.Zero)
                            {
                                try
                                {
                                    int size = (int)GlobalSize(hData);
                                    if (size > 0 && size < 5 * 1024 * 1024)
                                    {
                                        var bytes = new byte[size];
                                        Marshal.Copy(ptr, bytes, 0, size);
                                        saved[format] = bytes;
                                    }
                                }
                                finally
                                {
                                    GlobalUnlock(hData);
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                CloseClipboard();
            }
        }

        return new ClipboardSnapshot(saved);
    }

    public static bool SetTransientDictationText(string text)
    {
        if (string.IsNullOrEmpty(text) || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        if (!OpenClipboardWithRetry(500))
        {
            return false;
        }

        try
        {
            EmptyClipboard();

            // 1. Set CF_UNICODETEXT
            byte[] textBytes = Encoding.Unicode.GetBytes(text + "\0");
            IntPtr hText = GlobalAlloc(0x0002 /* GMEM_MOVEABLE */, (UIntPtr)textBytes.Length);
            if (hText != IntPtr.Zero)
            {
                IntPtr pText = GlobalLock(hText);
                if (pText != IntPtr.Zero)
                {
                    Marshal.Copy(textBytes, 0, pText, textBytes.Length);
                    GlobalUnlock(hText);
                    SetClipboardData(CF_UNICODETEXT, hText);
                }
            }

            // 2. Exclude from Windows 10/11 Win+V history and Cloud Clipboard by setting DWORD 0
            SetZeroDwordFormat(_formatCanIncludeInClipboardHistory);
            SetZeroDwordFormat(_formatCanUploadToCloudClipboard);
            SetZeroDwordFormat(_formatClipboardViewerIgnore);

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    public static void RestoreSnapshotAsync(ClipboardSnapshot snapshot, int delayMs = 400)
    {
        if (snapshot == null || snapshot.SavedData.Count == 0 || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        Task.Delay(delayMs).ContinueWith(_ =>
        {
            if (OpenClipboardWithRetry(500))
            {
                try
                {
                    EmptyClipboard();
                    foreach (var (format, bytes) in snapshot.SavedData)
                    {
                        IntPtr hMem = GlobalAlloc(0x0002 /* GMEM_MOVEABLE */, (UIntPtr)bytes.Length);
                        if (hMem != IntPtr.Zero)
                        {
                            IntPtr ptr = GlobalLock(hMem);
                            if (ptr != IntPtr.Zero)
                            {
                                Marshal.Copy(bytes, 0, ptr, bytes.Length);
                                GlobalUnlock(hMem);
                                SetClipboardData(format, hMem);
                            }
                        }
                    }
                }
                finally
                {
                    CloseClipboard();
                }
            }
        }, TaskScheduler.Default);
    }

    private static void SetZeroDwordFormat(uint format)
    {
        if (format == 0) return;

        IntPtr hMem = GlobalAlloc(0x0002 /* GMEM_MOVEABLE */, (UIntPtr)4);
        if (hMem != IntPtr.Zero)
        {
            IntPtr ptr = GlobalLock(hMem);
            if (ptr != IntPtr.Zero)
            {
                Marshal.WriteInt32(ptr, 0); // DWORD 0 indicates false / exclude
                GlobalUnlock(hMem);
                SetClipboardData(format, hMem);
            }
        }
    }

    private static bool OpenClipboardWithRetry(int timeoutMs)
    {
        var start = DateTime.UtcNow;
        while ((DateTime.UtcNow - start).TotalMilliseconds < timeoutMs)
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                return true;
            }
            Thread.Sleep(20);
        }
        return false;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll")]
    private static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);
}
