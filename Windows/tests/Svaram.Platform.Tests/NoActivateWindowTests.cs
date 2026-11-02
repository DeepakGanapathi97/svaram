// Windows/tests/Svaram.Platform.Tests/NoActivateWindowTests.cs
// Unit tests for NoActivateWindow bottom-center position calculation and message handling

using Svaram.Platform.Windowing;
using Xunit;

namespace Svaram.Platform.Tests;

public class NoActivateWindowTests
{
    [Fact]
    public void TestCalculateBottomCenterPosition()
    {
        double widthDip = 260.0;
        double heightDip = 64.0;
        double bottomMarginDip = 44.0;

        var (left, top) = NoActivateWindow.CalculateBottomCenterPosition(
            widthDip,
            heightDip,
            bottomMarginDip,
            fallbackScreenWidth: 1920.0,
            fallbackScreenHeight: 1080.0
        );

        // (1920 - 260) / 2 = 830
        Assert.Equal(830.0, left);
        // 1080 - 64 - 44 = 972
        Assert.Equal(972.0, top);
    }

    [Fact]
    public void TestHandleMouseActivateReturnsNoActivate()
    {
        bool handled = false;
        var result = NoActivateWindow.HandleMouseActivate(NoActivateWindow.WM_MOUSEACTIVATE, ref handled);

        Assert.True(handled);
        Assert.Equal((System.IntPtr)NoActivateWindow.MA_NOACTIVATE, result);
    }
}
