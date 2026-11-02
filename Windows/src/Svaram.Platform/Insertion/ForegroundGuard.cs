// Windows/src/Svaram.Platform/Insertion/ForegroundGuard.cs
// Manages foreground window tracking, window focus restoration, and elevation checks

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Svaram.Platform.Insertion;

public static class ForegroundGuard
{
    public static IntPtr GetActiveForegroundWindow()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return IntPtr.Zero;
        return GetForegroundWindow();
    }

    public static bool TryRestoreForegroundWindow(IntPtr targetHwnd)
    {
        if (targetHwnd == IntPtr.Zero || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return true;
        }

        IntPtr current = GetForegroundWindow();
        if (current == targetHwnd)
        {
            return true;
        }

        try
        {
            // Attach input threads to allow SetForegroundWindow across different process threads
            uint currentThread = GetCurrentThreadId();
            uint targetThread = GetWindowThreadProcessId(targetHwnd, out _);

            AttachThreadInput(currentThread, targetThread, true);
            bool restored = SetForegroundWindow(targetHwnd);
            BringWindowToTop(targetHwnd);
            AttachThreadInput(currentThread, targetThread, false);

            return restored;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsProcessElevated(int processId)
    {
        if (processId <= 0 || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        IntPtr hProcess = IntPtr.Zero;
        IntPtr hToken = IntPtr.Zero;

        try
        {
            hProcess = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, processId);
            if (hProcess == IntPtr.Zero) return false;

            if (OpenProcessToken(hProcess, 0x0008 /* TOKEN_QUERY */, out hToken))
            {
                int elevationSize = Marshal.SizeOf<TOKEN_ELEVATION>();
                IntPtr pElevation = Marshal.AllocHGlobal(elevationSize);
                try
                {
                    if (GetTokenInformation(hToken, 20 /* TokenElevation */, pElevation, (uint)elevationSize, out _))
                    {
                        var elevation = Marshal.PtrToStructure<TOKEN_ELEVATION>(pElevation);
                        return elevation.TokenIsElevated != 0;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(pElevation);
                }
            }
        }
        catch
        {
            // Assume not elevated on exception
        }
        finally
        {
            if (hToken != IntPtr.Zero) CloseHandle(hToken);
            if (hProcess != IntPtr.Zero) CloseHandle(hProcess);
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_ELEVATION
    {
        public int TokenIsElevated;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, IntPtr TokenInformation, uint TokenInformationLength, out uint ReturnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
