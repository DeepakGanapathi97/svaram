// Windows/src/Svaram.Platform/Windowing/NoActivateWindow.cs
// Native Win32 window styles (WS_EX_NOACTIVATE, tool window, topmost) and monitor work-area positioning

using System;
using System.Runtime.InteropServices;

namespace Svaram.Platform.Windowing;

public static class NoActivateWindow
{
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_TOPMOST = 0x00000008;
    public const int GWL_EXSTYLE = -20;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;

    public static void ApplyNoActivateStyles(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        try
        {
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST);
        }
        catch
        {
            // Suppress P/Invoke failure
        }
    }

    public static IntPtr HandleMouseActivate(int msg, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    public static (double Left, double Top) CalculateBottomCenterPosition(
        double widthDip,
        double heightDip,
        double bottomMarginDip = 44.0,
        double fallbackScreenWidth = 1920.0,
        double fallbackScreenHeight = 1080.0)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            double leftFallback = (fallbackScreenWidth - widthDip) / 2.0;
            double topFallback = fallbackScreenHeight - heightDip - bottomMarginDip;
            return (leftFallback, topFallback);
        }

        try
        {
            GetCursorPos(out var pt);
            IntPtr hMonitor = MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);

            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMonitor, ref mi))
            {
                int workWidth = mi.rcWork.Right - mi.rcWork.Left;
                double left = mi.rcWork.Left + (workWidth - widthDip) / 2.0;
                double top = mi.rcWork.Bottom - heightDip - bottomMarginDip;
                return (left, top);
            }
        }
        catch
        {
            // Fallback
        }

        return ((fallbackScreenWidth - widthDip) / 2.0, fallbackScreenHeight - heightDip - bottomMarginDip);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
