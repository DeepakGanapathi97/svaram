using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies <see cref="HotkeyStateMachine"/> push-to-talk, double-tap lock, suppression, and auto-repeat handling for custom keys and chords.</summary>
public sealed class CustomHotkeyStateMachineTests
{
    private static HotkeyKeyEvent Down(int vk, bool extended = false, DateTimeOffset? ts = null) =>
        new(vk, 0, IsExtended: extended, IsInjected: false, IsKeyDown: true, Timestamp: ts);

    private static HotkeyKeyEvent Up(int vk, bool extended = false, DateTimeOffset? ts = null) =>
        new(vk, 0, IsExtended: extended, IsInjected: false, IsKeyDown: false, Timestamp: ts);

    /// <summary>Verifies hold-to-talk, double-tap lock, suppression, and auto-repeat filtering on standalone custom keys.</summary>
    [Theory]
    [InlineData(HotkeyKeyCatalog.CapsLock)]
    [InlineData(HotkeyKeyCatalog.Insert)]
    [InlineData(HotkeyKeyCatalog.Pause)]
    [InlineData(HotkeyKeyCatalog.ScrollLock)]
    [InlineData(HotkeyKeyCatalog.F13)]
    public void StandaloneUnusedKeyHoldDoubleTapAndSuppressionWork(int customVk)
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        bool recording = false;
        bool locked = false;
        int starts = 0, promotes = 0, stops = 0, cancels = 0;

        HotkeyStateMachine machine = new(
            HotkeyOption.CtrlWin,
            () => recording,
            () => recording,
            time,
            () => locked)
        {
            CustomHotkey = CustomHotkeyBinding.Create([customVk]),
        };

        HotkeyDecision Apply(HotkeyDecision d)
        {
            if (d.Cancel) { recording = false; locked = false; cancels++; }
            if (d.Stop) { recording = false; locked = false; stops++; }
            if (d.Start) { recording = true; locked = false; starts++; }
            if (d.PromoteToLocked) { locked = true; promotes++; }
            return d;
        }

        // 1. Key down starts and suppresses OS side-effect (e.g., Caps Lock toggle); auto-repeat down also suppresses without re-triggering.
        HotkeyDecision d1 = Apply(machine.ProcessKeyEvent(Down(customVk, ts: time.GetUtcNow())));
        Assert.True(d1.Start);
        Assert.True(d1.Suppress);
        Assert.Equal(1, starts);

        time.Advance(TimeSpan.FromMilliseconds(120));
        HotkeyDecision repeat = Apply(machine.ProcessKeyEvent(Down(customVk, ts: time.GetUtcNow())));
        Assert.False(repeat.Start);
        Assert.False(repeat.Stop);
        Assert.True(repeat.Suppress);

        time.Advance(TimeSpan.FromMilliseconds(200)); // total 320ms >= 250ms hold
        HotkeyDecision dUp = Apply(machine.ProcessKeyEvent(Up(customVk, ts: time.GetUtcNow())));
        Assert.True(dUp.Stop);
        Assert.True(dUp.Suppress);
        Assert.Equal(1, stops);

        // 2. Double-tap locks hands-free and third tap stops.
        time.Advance(TimeSpan.FromSeconds(1));
        Apply(machine.ProcessKeyEvent(Down(customVk, ts: time.GetUtcNow())));
        time.Advance(TimeSpan.FromMilliseconds(70));
        Apply(machine.ProcessKeyEvent(Up(customVk, ts: time.GetUtcNow())));
        time.Advance(TimeSpan.FromMilliseconds(100));
        Apply(machine.ProcessKeyEvent(Down(customVk, ts: time.GetUtcNow())));
        Assert.Equal(1, promotes);
        Assert.True(locked);
        Apply(machine.ProcessKeyEvent(Up(customVk, ts: time.GetUtcNow())));
        Assert.True(locked);

        time.Advance(TimeSpan.FromMilliseconds(500));
        Apply(machine.ProcessKeyEvent(Down(customVk, ts: time.GetUtcNow())));
        Apply(machine.ProcessKeyEvent(Up(customVk, ts: time.GetUtcNow())));
        Assert.Equal(2, stops);
        Assert.Equal(0, cancels);
    }

    /// <summary>Verifies multi-key custom chords suppress non-modifier keys and transition on release.</summary>
    [Fact]
    public void CustomChordCtrlPlusSpaceSuppressesSpaceAndHandlesRelease()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        bool recording = false;
        int starts = 0, stops = 0;

        HotkeyStateMachine machine = new(
            HotkeyOption.CtrlWin,
            () => recording,
            () => recording,
            time)
        {
            CustomHotkey = CustomHotkeyBinding.Create([HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.Space]),
        };

        // Space alone should not start or suppress.
        HotkeyDecision bareSpace = machine.ProcessKeyEvent(Down(HotkeyKeyCatalog.Space, ts: time.GetUtcNow()));
        Assert.False(bareSpace.Start);
        Assert.False(bareSpace.Suppress);
        machine.ProcessKeyEvent(Up(HotkeyKeyCatalog.Space, ts: time.GetUtcNow()));

        // Ctrl then Space starts and suppresses Space!
        time.Advance(TimeSpan.FromMilliseconds(200));
        HotkeyDecision ctrlDown = machine.ProcessKeyEvent(Down(HotkeyKeyCatalog.LeftControl, ts: time.GetUtcNow()));
        Assert.False(ctrlDown.Start);
        Assert.False(ctrlDown.Suppress);

        HotkeyDecision spaceDown = machine.ProcessKeyEvent(Down(HotkeyKeyCatalog.Space, ts: time.GetUtcNow()));
        Assert.True(spaceDown.Start);
        Assert.True(spaceDown.Suppress);
        recording = true;
        starts++;

        time.Advance(TimeSpan.FromMilliseconds(350));
        HotkeyDecision spaceUp = machine.ProcessKeyEvent(Up(HotkeyKeyCatalog.Space, ts: time.GetUtcNow()));
        Assert.True(spaceUp.Stop);
        Assert.True(spaceUp.Suppress);
        recording = false;
        stops++;

        machine.ProcessKeyEvent(Up(HotkeyKeyCatalog.LeftControl, ts: time.GetUtcNow()));
        Assert.Equal(1, starts);
        Assert.Equal(1, stops);
    }

    /// <summary>Verifies single-modifier custom triggers cancel silently when typed as part of a chord.</summary>
    [Fact]
    public void CustomSingleModifierRightShiftCancelsOnUnrelatedKeyChord()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        bool recording = false;
        int starts = 0, cancels = 0;

        HotkeyStateMachine machine = new(
            HotkeyOption.CtrlWin,
            () => recording,
            () => recording,
            time)
        {
            CustomHotkey = CustomHotkeyBinding.Create([HotkeyKeyCatalog.RightShift]),
        };

        HotkeyDecision down = machine.ProcessKeyEvent(Down(HotkeyKeyCatalog.RightShift, ts: time.GetUtcNow()));
        Assert.True(down.Start);
        recording = true;
        starts++;

        time.Advance(TimeSpan.FromMilliseconds(80));
        HotkeyDecision shiftA = machine.ProcessKeyEvent(Down(0x41, ts: time.GetUtcNow())); // Right Shift + A while typing uppercase letter
        Assert.True(shiftA.Cancel);
        Assert.True(shiftA.CancelSilently);
        recording = false;
        cancels++;

        Assert.Equal(1, starts);
        Assert.Equal(1, cancels);
    }
}
