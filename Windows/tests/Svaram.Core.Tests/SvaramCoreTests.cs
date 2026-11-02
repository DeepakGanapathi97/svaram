using Xunit;
using Svaram.Core;

namespace Svaram.Core.Tests;

public class SvaramCoreTests
{
    [Fact]
    public void TestCoreVersionAndScaffolding()
    {
        Assert.Equal("1.0.0", SvaramCoreMarker.Version);
    }
}
