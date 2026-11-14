using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Svaram.Platform.Insertion;

[SupportedOSPlatform("windows6.0.6000")]
public static class ForegroundGuard
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenElevationClass = 20;

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenElevation
    {
        public uint TokenIsElevated;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(
        nint tokenHandle,
        int tokenInformationClass,
        out TokenElevation tokenInformation,
        uint tokenInformationLength,
        out uint returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);

    public static unsafe nint GetCurrentForegroundHwnd()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return 0;
        }
        return (nint)PInvoke.GetForegroundWindow().Value;
    }

    public static unsafe bool IsTargetWindowAliveAndForeground(nint expectedHwnd)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || expectedHwnd == 0)
        {
            return false;
        }
        HWND current = PInvoke.GetForegroundWindow();
        return !current.IsNull && (nint)current.Value == expectedHwnd && PInvoke.IsWindow(current);
    }

    public static bool IsProcessElevated(int processId)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || processId <= 0)
        {
            return false;
        }

        nint hProcess = OpenProcess(ProcessQueryLimitedInformation, false, (uint)processId);
        if (hProcess == 0)
        {
            return true;
        }

        try
        {
            if (!OpenProcessToken(hProcess, TokenQuery, out nint hToken) || hToken == 0)
            {
                return false;
            }

            try
            {
                bool ok = GetTokenInformation(
                    hToken,
                    TokenElevationClass,
                    out TokenElevation elevation,
                    (uint)Marshal.SizeOf<TokenElevation>(),
                    out _);
                return ok && elevation.TokenIsElevated != 0;
            }
            finally
            {
                CloseHandle(hToken);
            }
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }
}
