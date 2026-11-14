using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform.Windowing;

[SupportedOSPlatform("windows10.0.14393")]
public static class NoActivateWindow
{
    public const int WmMouseActivate = 0x0021;
    public const int MaNoActivate = 3;

    private const int GwlExStyle = -20;
    private const nint WsExToolWindow = 0x00000080;
    private const nint WsExTopMost = 0x00000008;
    private const nint WsExNoActivate = 0x08000000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

    public static nint GetWindowLongSafe(nint hWnd, int nIndex) =>
        nint.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);

    public static nint SetWindowLongSafe(nint hWnd, int nIndex, nint value) =>
        nint.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, value) : SetWindowLong32(hWnd, nIndex, (int)value);

    public static void ApplyNoActivateStyles(nint hwnd)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || hwnd == 0)
        {
            return;
        }

        nint currentStyle = GetWindowLongSafe(hwnd, GwlExStyle);
        nint desiredStyle = currentStyle | WsExNoActivate | WsExToolWindow | WsExTopMost;
        SetWindowLongSafe(hwnd, GwlExStyle, desiredStyle);

        PInvoke.SetWindowPos(
            new HWND(hwnd),
            new HWND(-1), // HWND_TOPMOST
            0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    public static (double LeftDip, double TopDip) ComputeBottomCenterDip(
        int workLeftPx,
        int workTopPx,
        int workRightPx,
        int workBottomPx,
        double dpiScale,
        double pillWidthDip = 360.0,
        double pillHeightDip = 72.0,
        double bottomMarginDip = 44.0)
    {
        _ = workTopPx;
        double safeScale = dpiScale > 0 ? dpiScale : 1.0;
        double workWidthDip = (workRightPx - workLeftPx) / safeScale;
        double workLeftDip = workLeftPx / safeScale;
        double workBottomDip = workBottomPx / safeScale;

        double left = workLeftDip + (workWidthDip - pillWidthDip) / 2.0;
        double top = workBottomDip - pillHeightDip - bottomMarginDip;
        return (Math.Round(left, 1), Math.Round(top, 1));
    }

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public static unsafe (double LeftDip, double TopDip) ComputeCurrentBottomCenterDip(
        nint hwnd,
        double pillWidthDip = 360.0,
        double pillHeightDip = 72.0,
        double bottomMarginDip = 44.0)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return (0, 0);
        }

        // Track whichever monitor hosts the user's active foreground window so multi-monitor setups show the pill where the user types.
        HWND fg = PInvoke.GetForegroundWindow();
        HWND target = !fg.IsNull && (nint)fg.Value != hwnd ? fg : new HWND(hwnd);
        HMONITOR monitor = PInvoke.MonitorFromWindow(target, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO info = new() { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            return (0, 0);
        }

        uint dpi = 0;
        try
        {
            if (GetDpiForMonitor((nint)monitor.Value, 0 /* MDT_EFFECTIVE_DPI */, out uint dpiX, out _) == 0 && dpiX > 0)
            {
                dpi = dpiX;
            }
        }
        catch
        {
            // Fallback below on older builds
        }

        if (dpi == 0)
        {
            dpi = !target.IsNull ? PInvoke.GetDpiForWindow(target) : 96;
        }
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;
        return ComputeBottomCenterDip(
            info.rcWork.left,
            info.rcWork.top,
            info.rcWork.right,
            info.rcWork.bottom,
            scale,
            pillWidthDip,
            pillHeightDip,
            bottomMarginDip);
    }

    public static nint WndProcNoActivate(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        _ = hwnd;
        _ = wParam;
        _ = lParam;
        if (msg == WmMouseActivate)
        {
            handled = true;
            return MaNoActivate;
        }
        return 0;
    }
}
