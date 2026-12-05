using Svaram.Models;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies the tray output-style submenu command mapping stays stable and collision-free.</summary>
public sealed class TrayIconTests
{
    /// <summary>Every output mode maps to a command id that resolves back to the same mode.</summary>
    [Fact]
    public void ModeCommandIdsRoundTripForEveryOutputMode()
    {
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            nuint id = TrayIcon.ModeCommandId(mode);
            Assert.True(TrayIcon.TryGetModeForCommand(id, out OutputMode resolved));
            Assert.Equal(mode, resolved);
        }
    }

    /// <summary>Mode command ids are unique and never overlap the fixed tray action ids.</summary>
    [Fact]
    public void ModeCommandIdsAreUniqueAndStartAfterActionCommands()
    {
        nuint[] ids = OutputModeExtensions.AllCases.Select(TrayIcon.ModeCommandId).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(id >= TrayIcon.ModeCommandBase));
        Assert.DoesNotContain((nuint)1001, ids);
        Assert.DoesNotContain((nuint)1006, ids);
    }

    /// <summary>Ids outside the mode range do not resolve to an output mode.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    [InlineData(1006)]
    [InlineData(1999)]
    [InlineData(9999)]
    public void NonModeCommandIdsDoNotResolve(int id)
    {
        Assert.False(TrayIcon.TryGetModeForCommand((nuint)id, out _));
    }

    /// <summary>An out-of-range high command id resolves to false instead of indexing past the mode list.</summary>
    [Fact]
    public void HugeCommandIdDoesNotResolveOrThrow()
    {
        Assert.False(TrayIcon.TryGetModeForCommand(nuint.MaxValue, out _));
    }
}
