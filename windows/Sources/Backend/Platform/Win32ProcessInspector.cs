using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

/// <summary>Win32 implementation of <see cref="IPlatformProcessInspector"/> using CsWin32 bindings and SafeHandles.</summary>
internal sealed class Win32ProcessInspector : IPlatformProcessInspector
{
    private const int MaxAumidLength = 130;
    private const int InitialImagePathCapacity = 1024;
    private const int MaxImagePathCapacity = 32_768;

    /// <summary>Gets the current Svaram process identifier.</summary>
    public int CurrentProcessId => Environment.ProcessId;

    /// <inheritdoc />
    public unsafe PlatformWindowProcessSnapshot? CaptureForegroundWindow()
    {
        HWND hwnd = PInvoke.GetForegroundWindow();
        if (hwnd.IsNull)
        {
            return null;
        }

        _ = PInvoke.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0)
        {
            return null;
        }

        string windowTitle = ReadWindowTitle(hwnd);
        ProcessMetadata meta = ReadProcessMetadata(pid, readAumid: false);
        bool isFrameHost = string.Equals(meta.ExecutableName, "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
        uint effectivePid = pid;

        if (isFrameHost)
        {
            uint childPid = ResolveHostedChildProcessId(hwnd, pid);
            if (childPid != 0)
            {
                effectivePid = childPid;
                meta = ReadProcessMetadata(childPid, readAumid: true);
            }
        }

        return new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(hwnd.Value),
            ProcessId: unchecked((int)effectivePid),
            ImagePath: meta.ImagePath,
            ExecutableName: meta.ExecutableName,
            FileDescription: meta.FileDescription,
            WindowTitle: windowTitle,
            ApplicationUserModelId: meta.ApplicationUserModelId,
            IsApplicationFrameHost: isFrameHost);
    }

    private static ProcessMetadata ReadProcessMetadata(uint pid, bool readAumid)
    {
        using SafeFileHandle handle = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION,
            bInheritHandle: false,
            pid);

        if (handle.IsInvalid)
        {
            return default;
        }

        string imagePath = ReadFullProcessImageName(handle);
        string exeName = imagePath.Length > 0 ? Path.GetFileName(imagePath) : string.Empty;
        string fileDescription = ReadFileDescription(imagePath);
        string aumid = readAumid ? ReadApplicationUserModelId(handle) : string.Empty;

        return new ProcessMetadata(imagePath, exeName, fileDescription, aumid);
    }

    private static string ReadFullProcessImageName(SafeFileHandle handle)
    {
        char[] buffer = new char[InitialImagePathCapacity];
        while (true)
        {
            uint size = (uint)buffer.Length;
            if (PInvoke.QueryFullProcessImageName(handle, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref size))
            {
                return size > 0 ? new string(buffer, 0, (int)size) : string.Empty;
            }

            int lastError = Marshal.GetLastPInvokeError();
            if (lastError != (int)WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER || buffer.Length >= MaxImagePathCapacity)
            {
                return string.Empty;
            }

            buffer = new char[Math.Min(buffer.Length * 2, MaxImagePathCapacity)];
        }
    }

    private static string ReadApplicationUserModelId(SafeFileHandle handle)
    {
        Span<char> stackBuffer = stackalloc char[MaxAumidLength];
        uint length = (uint)stackBuffer.Length;
        WIN32_ERROR status = PInvoke.GetApplicationUserModelId(handle, ref length, stackBuffer);
        if (status == WIN32_ERROR.ERROR_SUCCESS)
        {
            int used = Math.Min((int)length, stackBuffer.Length);
            return used > 0 ? stackBuffer[..used].TrimEnd('\0').ToString() : string.Empty;
        }

        if (status == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER && length is > 0 and <= 4096)
        {
            char[] heapBuffer = new char[length];
            status = PInvoke.GetApplicationUserModelId(handle, ref length, heapBuffer);
            if (status == WIN32_ERROR.ERROR_SUCCESS)
            {
                int used = Math.Min((int)length, heapBuffer.Length);
                return used > 0 ? heapBuffer.AsSpan(0, used).TrimEnd('\0').ToString() : string.Empty;
            }
        }

        return string.Empty;
    }

    private static string ReadFileDescription(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return string.Empty;
        }

        try
        {
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(imagePath);
            return string.IsNullOrWhiteSpace(info.FileDescription)
                ? string.Empty
                : info.FileDescription.Trim();
        }
        catch (Exception ex) when (ex is FileNotFoundException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return string.Empty;
        }
    }

    private static string ReadWindowTitle(HWND hwnd)
    {
        int length = PInvoke.GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        int capacity = Math.Min(length + 2, 4096);
        char[] buffer = new char[capacity];
        int copied = PInvoke.GetWindowText(hwnd, buffer);
        return copied > 0 ? new string(buffer, 0, copied) : string.Empty;
    }

    private static unsafe uint ResolveHostedChildProcessId(HWND frameHwnd, uint framePid)
    {
        uint coreWindowPid = 0;
        uint fallbackChildPid = 0;

        BOOL EnumChildCallback(HWND childHwnd, LPARAM lParam)
        {
            _ = lParam;
            _ = PInvoke.GetWindowThreadProcessId(childHwnd, out uint childPid);
            if (childPid != 0 && childPid != framePid)
            {
                Span<char> classBuffer = stackalloc char[128];
                int classLength = PInvoke.GetClassName(childHwnd, classBuffer);
                if (classLength > 0 && classBuffer[..classLength].SequenceEqual("Windows.UI.Core.CoreWindow"))
                {
                    coreWindowPid = childPid;
                    return false;
                }

                if (fallbackChildPid == 0)
                {
                    fallbackChildPid = childPid;
                }
            }

            return true;
        }

        WNDENUMPROC callback = EnumChildCallback;
        _ = PInvoke.EnumChildWindows(frameHwnd, callback, default);
        GC.KeepAlive(callback);

        return coreWindowPid != 0 ? coreWindowPid : fallbackChildPid;
    }

    private readonly record struct ProcessMetadata(
        string ImagePath,
        string ExecutableName,
        string FileDescription,
        string ApplicationUserModelId);
}
