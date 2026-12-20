using System.Text.Json;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies custom dictation shortcut canonicalization, validation, display labels, and JSON serialization.</summary>
public sealed class CustomHotkeyBindingTests
{
    /// <summary>Verifies canonical key sorting and formatting across standalone and chord shortcuts.</summary>
    [Fact]
    public void CanonicalizesAndFormatsCustomBindingsDeterministically()
    {
        CustomHotkeyBinding combo = CustomHotkeyBinding.Create([HotkeyKeyCatalog.Space, HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space]);
        Assert.Equal([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space], combo.KeyCodes);
        Assert.Equal("Ctrl + Space", combo.DisplayName);
        Assert.Equal("Ctrl Space", combo.PillBadge);
        Assert.Equal(["Ctrl", "Space"], combo.KeyCapLabels);
        Assert.True(combo.ContainsNonModifierKey);

        CustomHotkeyBinding f13 = CustomHotkeyBinding.Create([HotkeyKeyCatalog.F13]);
        Assert.Equal("F13", f13.DisplayName);
        Assert.Equal("F13", f13.PillBadge);
        Assert.Equal(["F13"], f13.KeyCapLabels);
        Assert.True(f13.ContainsNonModifierKey);

        CustomHotkeyBinding caps = CustomHotkeyBinding.Create([HotkeyKeyCatalog.CapsLock]);
        Assert.Equal("Caps Lock", caps.DisplayName);
        Assert.Equal("Caps", caps.PillBadge);
        Assert.Equal(["Caps Lock"], caps.KeyCapLabels);

        CustomHotkeyBinding rShift = CustomHotkeyBinding.Create([HotkeyKeyCatalog.RightShift]);
        Assert.Equal("Right Shift", rShift.DisplayName);
        Assert.Equal("R Shift", rShift.PillBadge);
        Assert.False(rShift.ContainsNonModifierKey);
    }

    /// <summary>Verifies custom shortcut JSON serialization round-trips through SvaramJsonContext.</summary>
    [Fact]
    public void JsonRoundTripsThroughSvaramJsonContext()
    {
        CustomHotkeyBinding binding = CustomHotkeyBinding.Create([HotkeyKeyCatalog.Insert]);
        string json = JsonSerializer.Serialize(binding, SvaramJsonContext.Default.CustomHotkeyBinding);
        CustomHotkeyBinding? roundTripped = JsonSerializer.Deserialize(json, SvaramJsonContext.Default.CustomHotkeyBinding);
        Assert.NotNull(roundTripped);
        Assert.Equal(binding, roundTripped);
        Assert.Equal("Insert", roundTripped.DisplayName);
    }

    /// <summary>Verifies safe standalone and single-modifier virtual keys pass validation.</summary>
    [Theory]
    [InlineData(HotkeyKeyCatalog.CapsLock)]
    [InlineData(HotkeyKeyCatalog.Insert)]
    [InlineData(HotkeyKeyCatalog.Pause)]
    [InlineData(HotkeyKeyCatalog.ScrollLock)]
    [InlineData(HotkeyKeyCatalog.F13)]
    [InlineData(HotkeyKeyCatalog.F20)]
    [InlineData(HotkeyKeyCatalog.F24)]
    [InlineData(HotkeyKeyCatalog.RightShift)]
    [InlineData(HotkeyKeyCatalog.LeftShift)]
    [InlineData(HotkeyKeyCatalog.LeftControl)]
    [InlineData(HotkeyKeyCatalog.LeftAlt)]
    public void ValidatorAcceptsSafeStandaloneAndModifierKeys(int vk)
    {
        HotkeyValidationResult result = CustomHotkeyValidator.Validate([vk]);
        Assert.True(result.IsValid, result.ErrorMessage);
    }

    /// <summary>Verifies bare typing keys and OS-reserved standalone keys fail validation.</summary>
    [Theory]
    [InlineData(0x41)] // A
    [InlineData(0x31)] // 1
    [InlineData(HotkeyKeyCatalog.Space)]
    [InlineData(HotkeyKeyCatalog.Enter)]
    [InlineData(HotkeyKeyCatalog.Tab)]
    [InlineData(HotkeyKeyCatalog.Backspace)]
    [InlineData(HotkeyKeyCatalog.Escape)]
    [InlineData(0x74)] // F5
    [InlineData(0x7A)] // F11
    [InlineData(HotkeyKeyCatalog.PrintScreen)]
    public void ValidatorRejectsTypingAndReservedUnmodifiedKeys(int vk)
    {
        HotkeyValidationResult result = CustomHotkeyValidator.Validate([vk]);
        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    /// <summary>Verifies valid chords, preset matching, and reserved OS chord rejection.</summary>
    [Fact]
    public void ValidatorAcceptsSafeChordsAndRejectsInvalidOrReservedChords()
    {
        // Valid custom chords
        Assert.True(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space]).IsValid);
        Assert.True(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.LeftShift, 0x44]).IsValid);
        Assert.True(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftAlt, HotkeyKeyCatalog.Space]).IsValid);
        Assert.True(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.RightAlt]).IsValid);

        // Matching built-in preset identification
        HotkeyValidationResult rCtrl = CustomHotkeyValidator.Validate([HotkeyKeyCatalog.RightControl]);
        Assert.True(rCtrl.IsValid);
        Assert.Equal(HotkeyOption.RightCtrl, rCtrl.MatchingPreset);

        HotkeyValidationResult rAlt = CustomHotkeyValidator.Validate([HotkeyKeyCatalog.RightAlt]);
        Assert.True(rAlt.IsValid);
        Assert.Equal(HotkeyOption.RightAlt, rAlt.MatchingPreset);

        // Invalid: left+right same modifier
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.RightControl]).IsValid);
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftShift, HotkeyKeyCatalog.RightShift]).IsValid);

        // Invalid: > 3 keys
        Assert.False(CustomHotkeyValidator.Validate([
            HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.LeftShift, HotkeyKeyCatalog.LeftAlt, HotkeyKeyCatalog.Space
        ]).IsValid);

        // Invalid: reserved OS/clipboard chords
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, 0x43]).IsValid); // Ctrl+C
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftControl, 0x56]).IsValid); // Ctrl+V
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.RightControl, 0x56]).IsValid); // RCtrl+V
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftAlt, HotkeyKeyCatalog.Tab]).IsValid);
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftWin, 0x4C]).IsValid); // Win+L
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.LeftAlt, 0x73]).IsValid); // Alt+F4

        // Invalid: multi-key without modifier
        Assert.False(CustomHotkeyValidator.Validate([HotkeyKeyCatalog.F13, HotkeyKeyCatalog.Space]).IsValid);
    }
}
