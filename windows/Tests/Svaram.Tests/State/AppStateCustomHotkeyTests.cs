using Svaram.Models;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies end-to-end custom shortcut recording, validation, persistence, and preset snapping in <see cref="Svaram.State.AppState"/>.</summary>
public sealed class AppStateCustomHotkeyTests
{
    /// <summary>Verifies end-to-end custom shortcut recording, validation, persistence, and preset reversion.</summary>
    [Fact(Timeout = 5000)]
    public async Task CustomShortcutRecordingPersistsAndOverridesPreset()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.False(harness.State.IsUsingCustomHotkey);
        Assert.Equal("Ctrl + Win", harness.State.ActiveHotkeyDisplayName);
        Assert.Equal("Ctrl Win", harness.State.ActiveHotkeyPillBadge);

        // Start recording -> live keys preview -> invalid bare letter 'A' rejected cleanly.
        harness.State.BeginShortcutRecording();
        Assert.True(harness.State.IsRecordingShortcut);

        harness.HotkeySource.SimulateCaptureKeys([0x41], isRelease: false);
        Assert.Equal(["A"], harness.State.ShortcutRecordingLiveKeys);

        harness.HotkeySource.SimulateCaptureKeys([0x41], isRelease: true);
        Assert.False(harness.State.IsRecordingShortcut);
        Assert.False(harness.State.IsUsingCustomHotkey);
        Assert.NotNull(harness.State.ShortcutRecordingError);

        // Valid unused single key: F13
        harness.State.BeginShortcutRecording();
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.F13], isRelease: false);
        Assert.Equal(["F13"], harness.State.ShortcutRecordingLiveKeys);
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.F13], isRelease: true);

        Assert.False(harness.State.IsRecordingShortcut);
        Assert.True(harness.State.IsUsingCustomHotkey);
        Assert.Null(harness.State.ShortcutRecordingError);
        Assert.True(harness.State.ShortcutSavedFeedback);
        Assert.Equal("F13", harness.State.ActiveHotkeyDisplayName);
        Assert.Equal("F13", harness.State.ActiveHotkeyPillBadge);
        Assert.Equal(CustomHotkeyBinding.Create([HotkeyKeyCatalog.F13]), harness.HotkeySource.CustomHotkey);

        // Selecting a built-in preset clears the custom override cleanly.
        harness.State.SelectedHotkey = HotkeyOption.RightCtrl;
        Assert.False(harness.State.IsUsingCustomHotkey);
        Assert.Null(harness.State.CustomHotkey);
        Assert.Null(harness.HotkeySource.CustomHotkey);
        Assert.Equal("Right Ctrl", harness.State.ActiveHotkeyDisplayName);

        // Recording a chord (Ctrl + Space) persists across SettingsStore reload.
        harness.State.BeginShortcutRecording();
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.LeftControl], isRelease: false);
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space], isRelease: false);
        Assert.Equal(["Ctrl", "Space"], harness.State.ShortcutRecordingLiveKeys);
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space], isRelease: true);
        Assert.Equal("Ctrl + Space", harness.State.ActiveHotkeyDisplayName);

        await harness.State.FlushStorageAsync(ct);

        using JsonSettingsStore reloadedStore = new(new StoragePaths(harness.RootDirectory), harness.Time);
        await reloadedStore.LoadAsync(ct);
        CustomHotkeyBinding? loaded = reloadedStore.GetCustomHotkey();
        Assert.Equal(CustomHotkeyBinding.Create([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space]), loaded);
    }

    /// <summary>Verifies Escape cancellation and preset-matching snap behavior during recording.</summary>
    [Fact(Timeout = 5000)]
    public async Task EscapeAndPresetMatchHandleCleanlyDuringRecording()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        harness.State.BeginShortcutRecording();
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.LeftControl], isRelease: false);
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.Escape], isRelease: false);
        Assert.False(harness.State.IsRecordingShortcut);
        Assert.Empty(harness.State.ShortcutRecordingLiveKeys);
        Assert.Null(harness.State.ShortcutRecordingError);

        // Recording exact Right Alt snaps cleanly to RightAlt preset.
        harness.State.BeginShortcutRecording();
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.RightAlt], isRelease: false);
        harness.HotkeySource.SimulateCaptureKeys([HotkeyKeyCatalog.RightAlt], isRelease: true);
        Assert.Equal(HotkeyOption.RightAlt, harness.State.SelectedHotkey);
        Assert.False(harness.State.IsUsingCustomHotkey);
    }
}
