namespace Svaram.SystemServices;

/// <summary>Pixel placement bounds computed for the floating dictation pill window.</summary>
/// <param name="X">Left screen coordinate in physical pixels.</param>
/// <param name="Y">Top screen coordinate in physical pixels.</param>
/// <param name="WidthPx">Window width in physical pixels.</param>
/// <param name="HeightPx">Window height in physical pixels.</param>
public readonly record struct FloatingWindowBounds(int X, int Y, int WidthPx, int HeightPx);

/// <summary>
/// Pure Win32 window-style bitmask and work-area placement policy for the borderless floating pill window.
/// </summary>
public static class FloatingWindowStylePolicy
{
    /// <summary>Popup top-level window style (<c>WS_POPUP</c>).</summary>
    public const int WsPopup = unchecked((int)0x80000000);

    /// <summary>Child window style (<c>WS_CHILD</c>).</summary>
    public const int WsChild = 0x40000000;

    /// <summary>Visible window style (<c>WS_VISIBLE</c>).</summary>
    public const int WsVisible = 0x10000000;

    /// <summary>Clip-siblings window style (<c>WS_CLIPSIBLINGS</c>).</summary>
    public const int WsClipSiblings = 0x04000000;

    /// <summary>Clip-children window style (<c>WS_CLIPCHILDREN</c>).</summary>
    public const int WsClipChildren = 0x02000000;

    /// <summary>Caption bar window style (<c>WS_CAPTION</c>).</summary>
    public const int WsCaption = 0x00C00000;

    /// <summary>Thin border window style (<c>WS_BORDER</c>).</summary>
    public const int WsBorder = 0x00800000;

    /// <summary>Dialog-frame border window style (<c>WS_DLGFRAME</c>).</summary>
    public const int WsDlgFrame = 0x00400000;

    /// <summary>System menu window style (<c>WS_SYSMENU</c>).</summary>
    public const int WsSysMenu = 0x00080000;

    /// <summary>Sizing border window style (<c>WS_THICKFRAME</c>).</summary>
    public const int WsThickFrame = 0x00040000;

    /// <summary>Minimize box window style (<c>WS_MINIMIZEBOX</c>).</summary>
    public const int WsMinimizeBox = 0x00020000;

    /// <summary>Maximize box window style (<c>WS_MAXIMIZEBOX</c>).</summary>
    public const int WsMaximizeBox = 0x00010000;

    /// <summary>
    /// Standard frame and caption style bits that must be stripped so Windows allocates no non-client border.
    /// </summary>
    public const int DisallowedStyleMask =
        WsChild |
        WsCaption |
        WsBorder |
        WsDlgFrame |
        WsThickFrame |
        WsSysMenu |
        WsMinimizeBox |
        WsMaximizeBox;

    /// <summary>Dialog modal frame extended style (<c>WS_EX_DLGMODALFRAME</c>).</summary>
    public const int WsExDlgModalFrame = 0x00000001;

    /// <summary>Topmost extended style (<c>WS_EX_TOPMOST</c>).</summary>
    public const int WsExTopMost = 0x00000008;

    /// <summary>Tool window extended style (<c>WS_EX_TOOLWINDOW</c>).</summary>
    public const int WsExToolWindow = 0x00000080;

    /// <summary>Raised window edge extended style (<c>WS_EX_WINDOWEDGE</c>).</summary>
    public const int WsExWindowEdge = 0x00000100;

    /// <summary>Sunken client edge extended style (<c>WS_EX_CLIENTEDGE</c>).</summary>
    public const int WsExClientEdge = 0x00000200;

    /// <summary>Static 3D edge extended style (<c>WS_EX_STATICEDGE</c>).</summary>
    public const int WsExStaticEdge = 0x00020000;

    /// <summary>Taskbar application window extended style (<c>WS_EX_APPWINDOW</c>).</summary>
    public const int WsExAppWindow = 0x00040000;

    /// <summary>Non-activating window extended style (<c>WS_EX_NOACTIVATE</c>).</summary>
    public const int WsExNoActivate = 0x08000000;

    /// <summary>Required extended style bits for the non-activating topmost tool window.</summary>
    public const int RequiredExStyleMask = WsExNoActivate | WsExToolWindow | WsExTopMost;

    /// <summary>Extended frame and taskbar bits stripped from the floating pill window.</summary>
    public const int DisallowedExStyleMask =
        WsExDlgModalFrame |
        WsExWindowEdge |
        WsExClientEdge |
        WsExStaticEdge |
        WsExAppWindow;

    /// <summary>
    /// Computes the borderless <c>WS_POPUP</c> <c>GWL_STYLE</c> value by stripping all non-client
    /// frame, caption, sizing, and system-menu flags while preserving visibility and clipping bits.
    /// </summary>
    public static int ComputeBorderlessPopupStyle(int currentStyle) =>
        (currentStyle & ~DisallowedStyleMask) | WsPopup;

    /// <summary>
    /// Computes the <c>GWL_EXSTYLE</c> value ensuring <c>WS_EX_NOACTIVATE</c>, <c>WS_EX_TOOLWINDOW</c>,
    /// and <c>WS_EX_TOPMOST</c> are present while stripping non-client edge and taskbar bits.
    /// </summary>
    public static int ComputeFloatingExStyle(int currentExStyle) =>
        (currentExStyle & ~DisallowedExStyleMask) | RequiredExStyleMask;

    /// <summary>Returns <see langword="true"/> when <paramref name="style"/> differs from the borderless popup target.</summary>
    public static bool NeedsStyleUpdate(int style) =>
        ComputeBorderlessPopupStyle(style) != style;

    /// <summary>Returns <see langword="true"/> when <paramref name="exStyle"/> differs from the floating tool-window target.</summary>
    public static bool NeedsExStyleUpdate(int exStyle) =>
        ComputeFloatingExStyle(exStyle) != exStyle;

    /// <summary>
    /// Computes physical-pixel bounds centered horizontally within a monitor work area at
    /// <paramref name="bottomMarginDip"/> DIPs above <paramref name="workBottom"/>.
    /// </summary>
    public static FloatingWindowBounds ComputeWindowBounds(
        int workLeft,
        int workTop,
        int workRight,
        int workBottom,
        int widthDip,
        int heightDip,
        double rasterizationScale = 1.0,
        int bottomMarginDip = 24)
    {
        double scale = double.IsFinite(rasterizationScale) && rasterizationScale > 0.25
            ? rasterizationScale
            : 1.0;
        int widthPx = Math.Max(120, (int)Math.Round(widthDip * scale));
        int heightPx = Math.Max(36, (int)Math.Round(heightDip * scale));
        int marginBottomPx = (int)Math.Round(Math.Max(0, bottomMarginDip) * scale);
        int x = workLeft + ((workRight - workLeft - widthPx) / 2);
        int y = workBottom - heightPx - marginBottomPx;
        return new FloatingWindowBounds(x, y, widthPx, heightPx);
    }
}
