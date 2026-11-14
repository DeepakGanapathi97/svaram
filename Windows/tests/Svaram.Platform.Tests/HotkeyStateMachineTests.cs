using Svaram.Core.Models;
using Svaram.Platform.Input;
using Xunit;

namespace Svaram.Platform.Tests;

public sealed class HotkeyStateMachineTests
{
    [Fact]
    public void HandsFreeSingleTapVsPushToTalkHold_WorkCorrectly()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        DateTimeOffset t0 = DateTimeOffset.UtcNow;

        // 1. Short tap (< 550ms) starts hands-free recording and keeps recording on release
        KeyEventResult down1 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0);
        Assert.Equal(HotkeyAction.StartRecording, down1.Action);
        Assert.True(down1.ShouldSwallow);
        Assert.True(down1.ShouldMaskAlt);
        Assert.True(sm.IsRecording);

        KeyEventResult up1 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: false, isInjected: false, t0.AddMilliseconds(90));
        Assert.Equal(HotkeyAction.None, up1.Action);
        Assert.True(sm.IsRecording);

        // 2. Second tap after > 250ms debounce stops recording
        KeyEventResult down2 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddMilliseconds(400));
        Assert.Equal(HotkeyAction.StopRecording, down2.Action);
        Assert.False(sm.IsRecording);

        KeyEventResult up2 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: false, isInjected: false, t0.AddMilliseconds(480));
        Assert.Equal(HotkeyAction.None, up2.Action);
        Assert.False(sm.IsRecording);

        // 3. Long hold (>= 550ms) -> push-to-talk stops immediately on release
        KeyEventResult down3 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddSeconds(2));
        Assert.Equal(HotkeyAction.StartRecording, down3.Action);

        KeyEventResult repeat3 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddSeconds(2.3));
        Assert.Equal(HotkeyAction.None, repeat3.Action);
        Assert.True(repeat3.ShouldSwallow);

        KeyEventResult up3 = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: false, isInjected: false, t0.AddSeconds(2.7));
        Assert.Equal(HotkeyAction.StopRecording, up3.Action);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void AltGrSyntheticPairVsDeliberateCtrlChord_AndEscapeCancellation()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        DateTimeOffset t0 = DateTimeOffset.UtcNow;

        // AltGr layout emits synthetic VK_LCONTROL ~2ms before VK_RMENU -> must still trigger StartRecording
        sm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, isKeyDown: true, isInjected: false, t0, scanCode: 0x21D);
        KeyEventResult rmenuAltGr = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddMilliseconds(3));
        Assert.Equal(HotkeyAction.StartRecording, rmenuAltGr.Action);

        // Escape cancels any active session and swallows Esc
        KeyEventResult esc = sm.ProcessKeyEvent(HotkeyStateMachine.VkEscape, isKeyDown: true, isInjected: false, t0.AddMilliseconds(200));
        Assert.Equal(HotkeyAction.CancelRecording, esc.Action);
        Assert.True(esc.ShouldSwallow);
        Assert.False(sm.IsSessionActive);

        // Clean up key up
        sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: false, isInjected: false, t0.AddMilliseconds(220));
        sm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, isKeyDown: false, isInjected: false, t0.AddMilliseconds(225), scanCode: 0x21D);

        // Escape when idle passes through without cancelling
        KeyEventResult escIdle = sm.ProcessKeyEvent(HotkeyStateMachine.VkEscape, isKeyDown: true, isInjected: false, t0.AddSeconds(1));
        Assert.Equal(HotkeyAction.None, escIdle.Action);
        Assert.False(escIdle.ShouldSwallow);

        // Deliberate LeftCtrl held > 25ms before RightAlt -> ignored as a shortcut chord
        sm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, isKeyDown: true, isInjected: false, t0.AddSeconds(2));
        KeyEventResult chordStart = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddSeconds(2).AddMilliseconds(100));
        Assert.Equal(HotkeyAction.None, chordStart.Action);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void ChordAbortDuringHold_AndTriggerKeyIsolationAndInjectedIgnore()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        DateTimeOffset t0 = DateTimeOffset.UtcNow;

        // Injected events must be completely ignored
        KeyEventResult injected = sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: true, t0);
        Assert.Equal(HotkeyAction.None, injected.Action);
        Assert.False(injected.ShouldSwallow);

        // Wrong Alt side ignored when RightAlt is selected
        KeyEventResult wrongSide = sm.ProcessKeyEvent(HotkeyStateMachine.VkLMenu, isKeyDown: true, isInjected: false, t0.AddMilliseconds(50));
        Assert.Equal(HotkeyAction.None, wrongSide.Action);
        Assert.False(sm.IsRecording);

        sm.ProcessKeyEvent(HotkeyStateMachine.VkLMenu, isKeyDown: false, isInjected: false, t0.AddMilliseconds(90));

        // Holding RightAlt then pressing 'C' (< 550ms) aborts accidental chord immediately
        sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddSeconds(1));
        Assert.True(sm.IsRecording);

        // SyncState while coordinator async startup is still pending (<350ms) must preserve IsRecording
        sm.SyncState(isRecording: false, isSessionActive: false, now: t0.AddSeconds(1).AddMilliseconds(50));
        Assert.True(sm.IsRecording);

        KeyEventResult chordKey = sm.ProcessKeyEvent('C', isKeyDown: true, isInjected: false, t0.AddSeconds(1).AddMilliseconds(80));
        Assert.Equal(HotkeyAction.CancelRecording, chordKey.Action);
        Assert.False(sm.IsRecording);

        // SyncState after grace window (>350ms) when coordinator reports stopped resets IsRecording cleanly
        sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: false, isInjected: false, t0.AddSeconds(1).AddMilliseconds(100));
        sm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, isKeyDown: true, isInjected: false, t0.AddSeconds(2));
        sm.SyncState(isRecording: false, isSessionActive: false, now: t0.AddSeconds(2).AddMilliseconds(500));
        Assert.False(sm.IsRecording);
    }
}
