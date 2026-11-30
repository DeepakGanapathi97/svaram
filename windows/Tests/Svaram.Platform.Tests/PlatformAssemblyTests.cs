using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies the Windows platform assembly loads and exposes its marker type.</summary>
public sealed class PlatformAssemblyTests
{
    /// <summary>Asserts the Svaram.Platform marker type resolves to the Svaram.Platform assembly.</summary>
    [Fact]
    public void PlatformAssemblyLoads()
    {
        Assert.Equal("Svaram.Platform", typeof(PlatformAssembly).Assembly.GetName().Name);
    }
}
