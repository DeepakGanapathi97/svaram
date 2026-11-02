// Windows/tests/Svaram.Platform.Tests/HotkeyStateMachineTests.cs
// Unit tests for HotkeyStateMachine: toggle, debounce, combo cancel, injected events, and AltGr layout detection

using System;
using Svaram.Platform.Input;
using Xunit;

namespace Svaram.Platform.Tests;

public class HotkeyStateMachineTests
{
    [Fact]
    public void TestToggleStartAndStopRecording()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        var t0 = DateTimeOffset.UtcNow;

        // First press down -> StartRecording
        var r1 = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0);
        Assert.Equal(HotkeyAction.StartRecording, r1.Action);
        Assert.False(r1.ShouldSwallow);
        Assert.False(r1.ShouldMaskAlt);
        Assert.True(sm.IsRecording);

        // Key up -> ShouldMaskAlt true
        var r2 = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: false, isInjected: false, timestamp: t0.AddMilliseconds(50));
        Assert.Equal(HotkeyAction.None, r2.Action);
        Assert.True(r2.ShouldMaskAlt);

        // Second press down (after 500ms debounce window) -> StopRecording
        var t1 = t0.AddMilliseconds(500);
        var r3 = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t1);
        Assert.Equal(HotkeyAction.StopRecording, r3.Action);
        Assert.True(r3.ShouldMaskAlt);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void TestDebounceWindowIgnoresImmediateSecondPress()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        var t0 = DateTimeOffset.UtcNow;

        // First press down
        sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0);
        sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: false, isInjected: false, timestamp: t0.AddMilliseconds(20));

        // Immediate second press at 100ms (< 250ms debounce)
        var bounceResult = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0.AddMilliseconds(100));
        Assert.Equal(HotkeyAction.None, bounceResult.Action);
        Assert.True(sm.IsRecording, "Should still be recording despite bounce");
        sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: false, isInjected: false, timestamp: t0.AddMilliseconds(120));

        // Third press at 350ms (> 250ms debounce)
        var validStop = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0.AddMilliseconds(350));
        Assert.Equal(HotkeyAction.StopRecording, validStop.Action);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void TestInjectedEventsAreCompletelyIgnored()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        var t0 = DateTimeOffset.UtcNow;

        // Injected press (e.g. from SendInput)
        var result = sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: true, timestamp: t0);
        Assert.Equal(HotkeyAction.None, result.Action);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void TestEscapeCancelsAndSwallowsOnlyWhileRecording()
    {
        var sm = new HotkeyStateMachine();
        var t0 = DateTimeOffset.UtcNow;

        // Esc while idle -> never swallowed, no action
        var r1 = sm.ProcessKeyEvent(HotkeyStateMachine.VK_ESCAPE, isKeyDown: true, isInjected: false, timestamp: t0);
        Assert.Equal(HotkeyAction.None, r1.Action);
        Assert.False(r1.ShouldSwallow);

        // Start recording
        sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0);
        Assert.True(sm.IsRecording);

        // Esc while recording -> cancels and swallows! (BUG-01 parity)
        var r2 = sm.ProcessKeyEvent(HotkeyStateMachine.VK_ESCAPE, isKeyDown: true, isInjected: false, timestamp: t0.AddMilliseconds(200));
        Assert.Equal(HotkeyAction.CancelRecording, r2.Action);
        Assert.True(r2.ShouldSwallow);
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void TestAltTabComboCancelsWithoutSwallowingTab()
    {
        var sm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        var t0 = DateTimeOffset.UtcNow;

        // Alt down
        sm.ProcessKeyEvent(HotkeyStateMachine.VK_RMENU, isKeyDown: true, isInjected: false, timestamp: t0);
        Assert.True(sm.IsRecording);

        // Tab pressed while Alt is down within 200ms
        var tabResult = sm.ProcessKeyEvent(HotkeyStateMachine.VK_TAB, isKeyDown: true, isInjected: false, timestamp: t0.AddMilliseconds(200));
        Assert.Equal(HotkeyAction.CancelRecording, tabResult.Action);
        Assert.False(tabResult.ShouldSwallow, "Must NOT swallow Tab so Alt+Tab window switching works seamlessly");
        Assert.False(sm.IsRecording);
    }

    [Fact]
    public void TestAltGrKeyboardLayoutDetection()
    {
        // Hindi InScript: 0x0439
        Assert.True(HotkeyStateMachine.IsAltGrKeyboardLayout((IntPtr)0x04390439));
        // French: 0x040C
        Assert.True(HotkeyStateMachine.IsAltGrKeyboardLayout((IntPtr)0x040C040C));
        // German: 0x0407
        Assert.True(HotkeyStateMachine.IsAltGrKeyboardLayout((IntPtr)0x04070407));
        // US English: 0x0409 (standard non-AltGr)
        Assert.False(HotkeyStateMachine.IsAltGrKeyboardLayout((IntPtr)0x04090409));
    }
}
