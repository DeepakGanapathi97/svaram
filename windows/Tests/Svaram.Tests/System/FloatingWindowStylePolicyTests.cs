using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies pure Win32 borderless popup style masks and work-area placement for the floating pill window.</summary>
public sealed class FloatingWindowStylePolicyTests
{
    /// <summary>
    /// Verifies that the observed WinUI style <c>0x14480000</c> (<c>WS_VISIBLE | WS_CLIPSIBLINGS | WS_DLGFRAME | WS_SYSMENU</c>)
    /// is normalized to <c>WS_POPUP | WS_VISIBLE | WS_CLIPSIBLINGS</c> (<c>0x94000000</c>) with zero frame or menu flags.
    /// </summary>
    [Fact]
    public void ObservedWinUiPillStyleStripsDlgFrameAndSysMenuAndAppliesPopup()
    {
        const int ObservedWinUiStyle = 0x14480000;

        int normalized = FloatingWindowStylePolicy.ComputeBorderlessPopupStyle(ObservedWinUiStyle);

        Assert.Equal(unchecked((int)0x94000000), normalized);
        Assert.True((normalized & FloatingWindowStylePolicy.WsPopup) != 0);
        Assert.True((normalized & FloatingWindowStylePolicy.WsVisible) != 0);
        Assert.True((normalized & FloatingWindowStylePolicy.WsClipSiblings) != 0);
        Assert.Equal(0, normalized & FloatingWindowStylePolicy.DisallowedStyleMask);
        Assert.False(FloatingWindowStylePolicy.NeedsStyleUpdate(normalized));
        Assert.True(FloatingWindowStylePolicy.NeedsStyleUpdate(ObservedWinUiStyle));
    }

    /// <summary>Verifies all overlapped frame, border, caption, sizing, button, and child flags are cleared.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0x00CF0000)] // WS_OVERLAPPEDWINDOW
    [InlineData(0x14CF0000)] // WS_VISIBLE | WS_CLIPSIBLINGS | WS_OVERLAPPEDWINDOW
    [InlineData(0x56000000)] // WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN
    [InlineData(0x00C00000)] // WS_CAPTION (WS_BORDER | WS_DLGFRAME)
    [InlineData(0x00800000)] // WS_BORDER
    [InlineData(0x00400000)] // WS_DLGFRAME
    [InlineData(0x00040000)] // WS_THICKFRAME
    [InlineData(0x00080000)] // WS_SYSMENU
    public void ComputeBorderlessPopupStyleRemovesEveryChromeFlagAndPreservesVisibilityAndClipping(int inputStyle)
    {
        int result = FloatingWindowStylePolicy.ComputeBorderlessPopupStyle(inputStyle);

        Assert.Equal(FloatingWindowStylePolicy.WsPopup, result & FloatingWindowStylePolicy.WsPopup);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsDlgFrame);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsBorder);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsCaption);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsThickFrame);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsSysMenu);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsMinimizeBox);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsMaximizeBox);
        Assert.Equal(0, result & FloatingWindowStylePolicy.WsChild);
        Assert.Equal(
            inputStyle & (FloatingWindowStylePolicy.WsVisible | FloatingWindowStylePolicy.WsClipSiblings | FloatingWindowStylePolicy.WsClipChildren),
            result & (FloatingWindowStylePolicy.WsVisible | FloatingWindowStylePolicy.WsClipSiblings | FloatingWindowStylePolicy.WsClipChildren));
        Assert.Equal(result, FloatingWindowStylePolicy.ComputeBorderlessPopupStyle(result));
    }

    /// <summary>Verifies extended styles keep NOACTIVATE/TOOLWINDOW/TOPMOST and strip frame/taskbar flags.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0x00040301)] // WS_EX_APPWINDOW | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_DLGMODALFRAME
    [InlineData(0x00420000)] // WS_EX_LAYOUTRTL | WS_EX_STATICEDGE
    public void ComputeFloatingExStyleRequiresFloatingFlagsAndStripsEdgeAndAppWindowFlags(int inputExStyle)
    {
        const int WsExLayoutRtl = 0x00400000;
        int result = FloatingWindowStylePolicy.ComputeFloatingExStyle(inputExStyle);

        Assert.Equal(FloatingWindowStylePolicy.RequiredExStyleMask, result & FloatingWindowStylePolicy.RequiredExStyleMask);
        Assert.Equal(0, result & FloatingWindowStylePolicy.DisallowedExStyleMask);
        Assert.Equal(inputExStyle & WsExLayoutRtl, result & WsExLayoutRtl);
        Assert.False(FloatingWindowStylePolicy.NeedsExStyleUpdate(result));
    }

    /// <summary>Verifies monitor work-area centering, DPI scaling, clamping, and bottom-margin placement.</summary>
    [Fact]
    public void ComputeWindowBoundsCentersHorizontallyAndAnchorsAboveWorkAreaBottom()
    {
        FloatingWindowBounds primary100 = FloatingWindowStylePolicy.ComputeWindowBounds(
            workLeft: 0,
            workTop: 0,
            workRight: 1920,
            workBottom: 1032,
            widthDip: 173,
            heightDip: 82,
            rasterizationScale: 1.0,
            bottomMarginDip: 4);

        Assert.Equal(new FloatingWindowBounds(873, 946, 173, 82), primary100);

        FloatingWindowBounds secondary150 = FloatingWindowStylePolicy.ComputeWindowBounds(
            workLeft: 1920,
            workTop: 0,
            workRight: 4480,
            workBottom: 1392,
            widthDip: 174,
            heightDip: 82,
            rasterizationScale: 1.5,
            bottomMarginDip: 4);

        Assert.Equal(261, secondary150.WidthPx);
        Assert.Equal(123, secondary150.HeightPx);
        Assert.Equal(1920 + ((2560 - 261) / 2), secondary150.X);
        Assert.Equal(1392 - 123 - 6, secondary150.Y);

        FloatingWindowBounds clampedMin = FloatingWindowStylePolicy.ComputeWindowBounds(
            workLeft: 0,
            workTop: 0,
            workRight: 1000,
            workBottom: 800,
            widthDip: 10,
            heightDip: 10,
            rasterizationScale: 0.0,
            bottomMarginDip: -5);

        Assert.Equal(new FloatingWindowBounds(440, 764, 120, 36), clampedMin);
    }
}
