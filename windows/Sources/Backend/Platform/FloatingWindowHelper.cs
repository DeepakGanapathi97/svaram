using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

/// <summary>Win32 window-style and non-activating positioning helpers for the floating dictation pill window.</summary>
public static unsafe class FloatingWindowHelper
{
    /// <summary>Configures a WinUI 3 pill window handle as a topmost non-activating tool window without focus stealing.</summary>
    public static void ConfigureFloatingPillWindow(nint hwnd)
    {
        if (hwnd == 0)
        {
            return;
        }

        HWND handle = new((void*)hwnd);
        int exStyle = PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        const int TargetFlags = (int)(WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST);
        if ((exStyle & TargetFlags) != TargetFlags)
        {
            _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, exStyle | TargetFlags);
        }

        const SET_WINDOW_POS_FLAGS PosFlags =
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE |
            SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED;
        _ = PInvoke.SetWindowPos(handle, new HWND((void*)-1), 0, 0, 0, 0, PosFlags);
    }

    /// <summary>Positions and optionally shows/hides the floating pill centered near the bottom work area of the active monitor.</summary>
    public static void SetFloatingPillVisibility(nint hwnd, bool visible, int widthDip, int heightDip, double rasterizationScale = 1.0)
    {
        if (hwnd == 0)
        {
            return;
        }

        HWND handle = new((void*)hwnd);
        if (!visible)
        {
            _ = PInvoke.SetWindowPos(
                handle,
                new HWND((void*)-1),
                0,
                0,
                0,
                0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
                SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE |
                SET_WINDOW_POS_FLAGS.SWP_HIDEWINDOW);
            return;
        }

        double scale = rasterizationScale > 0.25 ? rasterizationScale : 1.0;
        int widthPx = Math.Max(120, (int)Math.Round(widthDip * scale));
        int heightPx = Math.Max(36, (int)Math.Round(heightDip * scale));

        HMONITOR monitor = PInvoke.MonitorFromWindow(handle, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        int x = 0;
        int y = 0;
        if (PInvoke.GetMonitorInfo(monitor, &info))
        {
            RECT work = info.rcWork;
            int marginBottomPx = (int)Math.Round(24 * scale);
            x = work.left + ((work.right - work.left - widthPx) / 2);
            y = work.bottom - heightPx - marginBottomPx;
        }

        const SET_WINDOW_POS_FLAGS ShowFlags =
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE |
            SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW;
        _ = PInvoke.SetWindowPos(handle, new HWND((void*)-1), x, y, widthPx, heightPx, ShowFlags);
    }
}
