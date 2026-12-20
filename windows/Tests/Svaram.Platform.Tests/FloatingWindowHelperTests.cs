using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies <see cref="FloatingWindowHelper"/> style computation and null-handle guards.</summary>
public sealed class FloatingWindowHelperTests
{
    /// <summary>Verifies the platform wrapper exposes the exact borderless <c>WS_POPUP</c> style and floating ex-style masks.</summary>
    [Fact]
    public void StyleMasksStripNonClientFrameFlagsAndPreserveFloatingFlags()
    {
        int style = FloatingWindowHelper.ComputeBorderlessPopupStyle(0x14480000);
        Assert.Equal(unchecked((int)0x94000000), style);
        Assert.Equal(0, style & FloatingWindowStylePolicy.DisallowedStyleMask);

        int exStyle = FloatingWindowHelper.ComputeFloatingExStyle(0x00040301);
        Assert.Equal(FloatingWindowStylePolicy.RequiredExStyleMask, exStyle);
    }

    /// <summary>Verifies zero window handles are safely ignored across all floating window helper methods.</summary>
    [Fact]
    public void ZeroHandleOperationsAreNoOps()
    {
        FloatingWindowHelper.ConfigureFloatingPillWindow(0);
        FloatingWindowHelper.EnsureFloatingPillWindowChrome(0, forceFrameChanged: true);
        FloatingWindowHelper.PositionFloatingPillWindow(0, 173, 82, 1.0, 4);
        FloatingWindowHelper.SetFloatingPillVisibility(0, visible: true, 173, 82, 1.0, 4);
        FloatingWindowHelper.SetFloatingPillVisibility(0, visible: false, 0, 0);
        FloatingWindowHelper.DetachFloatingPillWindow(0);
    }
}
