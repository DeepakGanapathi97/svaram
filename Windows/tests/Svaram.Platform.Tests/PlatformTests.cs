using Xunit;
using Svaram.Platform;

namespace Svaram.Platform.Tests;

public class PlatformTests
{
    [Fact]
    public void TestPlatformMarker()
    {
        Assert.Equal("Windows", PlatformMarker.Platform);
    }
}
