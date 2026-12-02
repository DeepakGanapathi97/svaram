using System.Text.Json;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies Windows-specific HotkeyOption values, labels, short badges, default, and JSON round-trip.</summary>
public sealed class HotkeyOptionTests
{
    /// <summary>Asserts Windows hotkey options have exact raw values, labels, badges, default, and shared usage hint.</summary>
    [Fact]
    public void WindowsHotkeyOptionsMatchSpecification()
    {
        IReadOnlyList<HotkeyOption> all = HotkeyOptionExtensions.AllCases;
        Assert.Equal([HotkeyOption.CtrlWin, HotkeyOption.RightAlt, HotkeyOption.RightCtrl], all);
        Assert.Equal(HotkeyOption.CtrlWin, HotkeyOptionExtensions.Default);

        Assert.Equal("ctrl_win", HotkeyOption.CtrlWin.ToRawValue());
        Assert.Equal("ctrl_win", HotkeyOption.CtrlWin.GetId());
        Assert.Equal("Ctrl + Win", HotkeyOption.CtrlWin.GetDisplayName());
        Assert.Equal("Ctrl Win", HotkeyOption.CtrlWin.GetPillBadge());

        Assert.Equal("right_alt", HotkeyOption.RightAlt.ToRawValue());
        Assert.Equal("right_alt", HotkeyOption.RightAlt.GetId());
        Assert.Equal("Right Alt", HotkeyOption.RightAlt.GetDisplayName());
        Assert.Equal("R Alt", HotkeyOption.RightAlt.GetPillBadge());

        Assert.Equal("right_ctrl", HotkeyOption.RightCtrl.ToRawValue());
        Assert.Equal("right_ctrl", HotkeyOption.RightCtrl.GetId());
        Assert.Equal("Right Ctrl", HotkeyOption.RightCtrl.GetDisplayName());
        Assert.Equal("R Ctrl", HotkeyOption.RightCtrl.GetPillBadge());

        foreach (HotkeyOption option in all)
        {
            Assert.Equal("Hold to speak and release to finish • Double-tap to lock hands-free", option.GetUsageHint());
            string json = JsonSerializer.Serialize(option, SvaramJsonContext.Default.HotkeyOption);
            Assert.Equal($"\"{option.ToRawValue()}\"", json);
            HotkeyOption roundTripped = JsonSerializer.Deserialize(json, SvaramJsonContext.Default.HotkeyOption);
            Assert.Equal(option, roundTripped);
        }
    }

    /// <summary>Asserts macOS-only hotkey raw values and invalid strings fail TryParseRawValue.</summary>
    [Theory]
    [InlineData("right_option")]
    [InlineData("left_option")]
    [InlineData("fn_globe")]
    [InlineData("")]
    [InlineData("CTRL_WIN")]
    [InlineData("नमस्ते 🚀")]
    public void MacOSAndUnknownHotkeyRawValuesAreRejected(string raw)
    {
        Assert.False(HotkeyOptionExtensions.TryParseRawValue(raw, out _));
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize($"\"{raw}\"", SvaramJsonContext.Default.HotkeyOption));
    }
}
