using System.Runtime.InteropServices;
using Svaram.SystemServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Svaram.Platform;

/// <summary>Win32 window-style, DWM transparency, and non-activating positioning helpers for the floating dictation pill window.</summary>
public static unsafe class FloatingWindowHelper
{
    private const nuint PillSubclassId = 1;

    /// <summary><c>DWMWA_COLOR_NONE</c>: tells DWM to draw no window border.</summary>
    private const uint DwmColorNone = 0xFFFFFFFE;

    private static readonly HWND HwndTopMost = new((void*)-1);
    private static readonly SUBCLASSPROC SubclassProcDelegate = PillSubclassProc;

    /// <summary>Computes the borderless <c>WS_POPUP</c> style value for the pill window.</summary>
    public static int ComputeBorderlessPopupStyle(int currentStyle) =>
        FloatingWindowStylePolicy.ComputeBorderlessPopupStyle(currentStyle);

    /// <summary>Computes the non-activating topmost tool-window extended style value for the pill window.</summary>
    public static int ComputeFloatingExStyle(int currentExStyle) =>
        FloatingWindowStylePolicy.ComputeFloatingExStyle(currentExStyle);

    /// <summary>
    /// Configures a WinUI 3 pill window handle as a borderless <c>WS_POPUP</c> topmost non-activating
    /// tool window with DWM per-pixel alpha compositing enabled (even when Windows Transparency effects are off).
    /// </summary>
    public static void ConfigureFloatingPillWindow(nint hwnd)
    {
        if (hwnd == 0)
        {
            return;
        }

        HWND handle = new((void*)hwnd);
        _ = PInvoke.SetWindowSubclass(handle, SubclassProcDelegate, PillSubclassId, 0);
        EnsureFloatingPillWindowChrome(hwnd, forceFrameChanged: true);
    }

    /// <summary>Removes the Win32 subclass hook installed by <see cref="ConfigureFloatingPillWindow"/>.</summary>
    public static void DetachFloatingPillWindow(nint hwnd)
    {
        if (hwnd == 0)
        {
            return;
        }

        HWND handle = new((void*)hwnd);
        _ = PInvoke.RemoveWindowSubclass(handle, SubclassProcDelegate, PillSubclassId);
    }

    /// <summary>
    /// Re-applies borderless <c>WS_POPUP</c> window styles, extended flags, and DWM transparency/chrome
    /// attributes if WinUI or <c>AppWindow</c> has modified them.
    /// </summary>
    public static void EnsureFloatingPillWindowChrome(nint hwnd, bool forceFrameChanged = false)
    {
        if (hwnd == 0)
        {
            return;
        }

        HWND handle = new((void*)hwnd);
        int currentStyle = PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        int targetStyle = FloatingWindowStylePolicy.ComputeBorderlessPopupStyle(currentStyle);
        bool styleUpdated = targetStyle != currentStyle;
        if (styleUpdated)
        {
            _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_STYLE, targetStyle);
        }

        int currentExStyle = PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        int targetExStyle = FloatingWindowStylePolicy.ComputeFloatingExStyle(currentExStyle);
        bool exStyleUpdated = targetExStyle != currentExStyle;
        if (exStyleUpdated)
        {
            _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, targetExStyle);
        }

        if (forceFrameChanged || styleUpdated || exStyleUpdated)
        {
            const SET_WINDOW_POS_FLAGS FrameFlags =
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
                SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE |
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED;
            _ = PInvoke.SetWindowPos(handle, HwndTopMost, 0, 0, 0, 0, FrameFlags);
        }

        ApplyDwmTransparencyAndChrome(handle);
    }

    /// <summary>
    /// Positions and sizes the floating pill centered near the bottom of the work area on the foreground
    /// window's monitor without changing its visibility, so layout can finish before reveal.
    /// </summary>
    public static void PositionFloatingPillWindow(
        nint hwnd,
        int widthDip,
        int heightDip,
        double rasterizationScale = 1.0,
        int bottomMarginDip = 24)
    {
        if (hwnd == 0)
        {
            return;
        }

        MoveAndSize(
            new HWND((void*)hwnd),
            widthDip,
            heightDip,
            rasterizationScale,
            bottomMarginDip,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    /// <summary>
    /// Positions and optionally shows/hides the floating pill centered near the bottom of the work area
    /// on the monitor of the app the user is dictating into (the foreground window), falling back to the
    /// pill's own monitor.
    /// </summary>
    /// <param name="hwnd">The pill window handle.</param>
    /// <param name="visible">Whether to show or hide the window.</param>
    /// <param name="widthDip">Window width in DIPs.</param>
    /// <param name="heightDip">Window height in DIPs.</param>
    /// <param name="rasterizationScale">The window's DPI scale.</param>
    /// <param name="bottomMarginDip">Gap between the window's bottom edge and the work area, in DIPs.</param>
    public static void SetFloatingPillVisibility(
        nint hwnd,
        bool visible,
        int widthDip,
        int heightDip,
        double rasterizationScale = 1.0,
        int bottomMarginDip = 24)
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
                HwndTopMost,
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

        MoveAndSize(
            handle,
            widthDip,
            heightDip,
            rasterizationScale,
            bottomMarginDip,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
    }

    private static void MoveAndSize(
        HWND handle,
        int widthDip,
        int heightDip,
        double rasterizationScale,
        int bottomMarginDip,
        SET_WINDOW_POS_FLAGS flags)
    {
        EnsureFloatingPillWindowChrome((nint)handle.Value, forceFrameChanged: false);

        HWND foreground = PInvoke.GetForegroundWindow();
        HWND anchor = foreground.IsNull || foreground == handle ? handle : foreground;
        HMONITOR monitor = PInvoke.MonitorFromWindow(anchor, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };

        FloatingWindowBounds bounds;
        if (PInvoke.GetMonitorInfo(monitor, &info))
        {
            RECT work = info.rcWork;
            bounds = FloatingWindowStylePolicy.ComputeWindowBounds(
                work.left,
                work.top,
                work.right,
                work.bottom,
                widthDip,
                heightDip,
                rasterizationScale,
                bottomMarginDip);
        }
        else
        {
            bounds = FloatingWindowStylePolicy.ComputeWindowBounds(
                0,
                0,
                widthDip,
                heightDip + bottomMarginDip,
                widthDip,
                heightDip,
                rasterizationScale,
                bottomMarginDip);
            bounds = bounds with { X = 0, Y = 0 };
        }

        _ = PInvoke.SetWindowPos(handle, HwndTopMost, bounds.X, bounds.Y, bounds.WidthPx, bounds.HeightPx, flags);
    }

    private static void ApplyDwmTransparencyAndChrome(HWND handle)
    {
        // The capsule draws its own rounded rim and shadow, so Windows 11 must not add a square
        // corner clip or the 1 px accent border it gives every top-level window.
        DWM_WINDOW_CORNER_PREFERENCE corners = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        _ = PInvoke.DwmSetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &corners, (uint)sizeof(DWM_WINDOW_CORNER_PREFERENCE));
        uint noBorder = DwmColorNone;
        _ = PInvoke.DwmSetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &noBorder, sizeof(uint));

        // Windows: Enabling DWM blur-behind with an off-screen 1x1 region marks the HWND's
        // redirection surface for per-pixel alpha blending without blurring client pixels, and
        // continues honoring transparency even when Windows "Transparency effects" is turned off.
        HRGN offscreenRegion = PInvoke.CreateRectRgn(-2, -2, -1, -1);
        DWM_BLURBEHIND blurBehind = new()
        {
            dwFlags = PInvoke.DWM_BB_ENABLE | PInvoke.DWM_BB_BLURREGION,
            fEnable = true,
            hRgnBlur = offscreenRegion,
        };
        _ = PInvoke.DwmEnableBlurBehindWindow(handle, &blurBehind);
        if (!offscreenRegion.IsNull)
        {
            _ = PInvoke.DeleteObject(offscreenRegion);
        }
    }

    private static LRESULT PillSubclassProc(
        HWND hWnd,
        uint uMsg,
        WPARAM wParam,
        LPARAM lParam,
        nuint uIdSubclass,
        nuint dwRefData)
    {
        switch (uMsg)
        {
            case PInvoke.WM_STYLECHANGING:
            {
                STYLESTRUCT* styleStruct = (STYLESTRUCT*)(nint)lParam.Value;
                if (styleStruct is not null)
                {
                    int index = unchecked((int)wParam.Value);
                    if (index == (int)WINDOW_LONG_PTR_INDEX.GWL_STYLE)
                    {
                        styleStruct->styleNew = (uint)FloatingWindowStylePolicy.ComputeBorderlessPopupStyle((int)styleStruct->styleNew);
                    }
                    else if (index == (int)WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE)
                    {
                        styleStruct->styleNew = (uint)FloatingWindowStylePolicy.ComputeFloatingExStyle((int)styleStruct->styleNew);
                    }
                }

                break;
            }

            case PInvoke.WM_NCCALCSIZE:
            {
                if (wParam.Value != 0)
                {
                    NCCALCSIZE_PARAMS* ncp = (NCCALCSIZE_PARAMS*)(nint)lParam.Value;
                    if (ncp is not null)
                    {
                        RECT windowRect = ncp->rgrc._0;
                        _ = PInvoke.DefSubclassProc(hWnd, uMsg, wParam, lParam);
                        ncp->rgrc._0 = windowRect;
                        return new LRESULT(0);
                    }
                }
                else
                {
                    RECT* rect = (RECT*)(nint)lParam.Value;
                    if (rect is not null)
                    {
                        RECT windowRect = *rect;
                        _ = PInvoke.DefSubclassProc(hWnd, uMsg, wParam, lParam);
                        *rect = windowRect;
                        return new LRESULT(0);
                    }
                }

                break;
            }

            case PInvoke.WM_ERASEBKGND:
            {
                RECT clientRect;
                if (PInvoke.GetClientRect(hWnd, &clientRect))
                {
                    // BLACK_BRUSH writes 0x00000000 (alpha=0) into the 32bpp redirection bitmap.
                    HGDIOBJ blackBrush = PInvoke.GetStockObject(GET_STOCK_OBJECT_FLAGS.BLACK_BRUSH);
                    using UnownedBrushHandle brushHandle = new((nint)blackBrush.Value);
                    _ = PInvoke.FillRect(new HDC((void*)(nint)wParam.Value), in clientRect, brushHandle);
                    return new LRESULT(1);
                }

                break;
            }

            case PInvoke.WM_DWMCOMPOSITIONCHANGED:
            case PInvoke.WM_THEMECHANGED:
            case PInvoke.WM_SETTINGCHANGE:
            {
                LRESULT result = PInvoke.DefSubclassProc(hWnd, uMsg, wParam, lParam);
                ApplyDwmTransparencyAndChrome(hWnd);
                return result;
            }

            case PInvoke.WM_NCDESTROY:
            {
                _ = PInvoke.RemoveWindowSubclass(hWnd, SubclassProcDelegate, uIdSubclass);
                break;
            }
        }

        return PInvoke.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private sealed class UnownedBrushHandle : SafeHandle
    {
        public UnownedBrushHandle(nint existingHandle)
            : base(0, ownsHandle: false)
        {
            SetHandle(existingHandle);
        }

        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle() => true;
    }
}
