using System;
using System.Runtime.InteropServices;

namespace Svaram.Win32.Shell;

public readonly record struct MonitorWorkBoundsDip(double Left, double Top, double Width, double Height, double Scale);

/// <summary>
/// PerMonitorV2 display topology, DWM Windows 11 corner rounding, and WS_EX_NOACTIVATE window style helpers.
/// </summary>
public static class MonitorDpiHelper
{
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int DwmaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    public static void ApplyWindows11RoundedCorners(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            int preference = DwmwcpRound;
            _ = DwmSetWindowAttribute(hwnd, DwmaWindowCornerPreference, ref preference, sizeof(int));
        }
        catch { }
    }

    public static void MakeNonActivatingOverlay(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        long exStyle = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        exStyle |= WsExNoActivate | WsExToolWindow;
        exStyle &= ~WsExTransparent;
        _ = SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(exStyle));
    }

    public static MonitorWorkBoundsDip GetActiveMonitorWorkBoundsDip(IntPtr targetWindowHwnd = default)
    {
        IntPtr hwnd = targetWindowHwnd != IntPtr.Zero ? targetWindowHwnd : GetForegroundWindow();
        IntPtr hMon = hwnd != IntPtr.Zero
            ? MonitorFromWindow(hwnd, MonitorDefaultToNearest)
            : (GetCursorPos(out POINT pt) ? MonitorFromPoint(pt, MonitorDefaultToNearest) : IntPtr.Zero);

        if (hMon == IntPtr.Zero && GetCursorPos(out POINT cur))
        {
            hMon = MonitorFromPoint(cur, MonitorDefaultToNearest);
        }

        if (hMon != IntPtr.Zero)
        {
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfoW(hMon, ref mi))
            {
                double scale = 1.0;
                if (GetDpiForMonitor(hMon, MdtEffectiveDpi, out uint dpiX, out _) == 0 && dpiX > 0)
                {
                    scale = dpiX / 96.0;
                }

                double left = mi.rcWork.left / scale;
                double top = mi.rcWork.top / scale;
                double width = (mi.rcWork.right - mi.rcWork.left) / scale;
                double height = (mi.rcWork.bottom - mi.rcWork.top) / scale;
                return new MonitorWorkBoundsDip(left, top, width, height, scale);
            }
        }

        return new MonitorWorkBoundsDip(0, 0, 1920, 1032, 1.0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left; public int top; public int right; public int bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public uint cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}
