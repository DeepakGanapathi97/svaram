using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies HotkeyStateMachine parity with macOS GlobalHotkeyService and Windows-specific hotkey transitions.</summary>
public sealed class HotkeyStateMachineTests
{
    private static HotkeyKeyEvent Down(int vk, int scanCode = 0, bool extended = false, bool injected = false, DateTimeOffset? ts = null) =>
        new(vk, scanCode, IsExtended: extended, IsInjected: injected, IsKeyDown: true, Timestamp: ts);

    private static HotkeyKeyEvent Up(int vk, int scanCode = 0, bool extended = false, bool injected = false, DateTimeOffset? ts = null) =>
        new(vk, scanCode, IsExtended: extended, IsInjected: injected, IsKeyDown: false, Timestamp: ts);

    /// <summary>
    /// Ports Swift AccessibilityAndHotkeyTests.globalHotkeyStateMachine:
    /// RightOption -> RightAlt (VK_RMENU extended), LeftOption -> LeftAlt (VK_LMENU ignored),
    /// Option+key chord -> RightAlt+key chord, and Fn/Globe -> RightCtrl (VK_RCONTROL extended).
    /// </summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.globalHotkeyStateMachine")]
    public void GlobalHotkeyStateMachineMatchesMacOSBehaviorOnWindowsOptions()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        bool recording = false;
        bool locked = false;
        bool sessionActive = false;
        int starts = 0;
        int promotes = 0;
        int stops = 0;
        int loudCancels = 0;
        int silentCancels = 0;
        int maskKeys = 0;

        HotkeyStateMachine machine = new(
            HotkeyOption.RightAlt,
            () => recording,
            () => sessionActive,
            time,
            () => locked);

        HotkeyDecision Send(HotkeyKeyEvent ev)
        {
            HotkeyDecision decision = machine.ProcessKeyEvent(ev);
            return ApplyDecision(decision);
        }

        HotkeyDecision ApplyDecision(HotkeyDecision decision)
        {
            if (decision.SendMaskKey)
            {
                maskKeys++;
            }

            if (decision.Cancel)
            {
                recording = false;
                locked = false;
                sessionActive = false;
                if (decision.CancelSilently)
                {
                    silentCancels++;
                }
                else
                {
                    loudCancels++;
                }
            }

            if (decision.Stop)
            {
                recording = false;
                locked = false;
                sessionActive = false;
                stops++;
            }

            if (decision.Start)
            {
                recording = true;
                locked = false;
                sessionActive = true;
                starts++;
            }

            if (decision.PromoteToLocked)
            {
                locked = true;
                promotes++;
            }

            return decision;
        }

        // Esc when idle must not cancel (BUG-02) and must never be swallowed.
        HotkeyDecision escIdle = Send(Down(VirtualKeys.Escape));
        Assert.False(escIdle.Cancel);
        Assert.False(escIdle.Suppress);
        Assert.Equal(0, loudCancels + silentCancels);

        // Left Alt ignored while Right Alt selected.
        Send(Down(VirtualKeys.LeftMenu));
        Send(Up(VirtualKeys.LeftMenu));
        Assert.Equal(0, starts);

        // 1. Hold Right Alt >= 0.25s and release -> starts PTT, stops on release without locking.
        HotkeyDecision holdStart = Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(holdStart.Start);
        Assert.False(holdStart.PromoteToLocked);
        Assert.False(holdStart.Suppress);
        Assert.Equal(1, starts);
        Assert.True(recording);

        time.Advance(TimeSpan.FromSeconds(0.30));
        HotkeyDecision holdRelease = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(holdRelease.Stop);
        Assert.True(holdRelease.SendMaskKey);
        Assert.False(recording);
        Assert.Equal(1, stops);
        Assert.Equal(0, promotes);
        Assert.Equal(1, maskKeys);

        // 2. Single quick tap (< 0.25s) with NO second tap within 0.35s -> never locks, expires silently.
        time.Advance(TimeSpan.FromSeconds(1.0));
        HotkeyDecision singleDown = Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(singleDown.Start);
        Assert.Equal(2, starts);

        time.Advance(TimeSpan.FromSeconds(0.08));
        HotkeyDecision singleRelease = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(singleRelease.ScheduleDoubleTapTimeout);
        Assert.True(singleRelease.SendMaskKey);
        Assert.Equal(2, maskKeys);
        Assert.True(recording);
        Assert.False(locked);

        time.Advance(TimeSpan.FromSeconds(0.30));
        HotkeyDecision notYetExpired = ApplyDecision(machine.ExpirePendingDoubleTap());
        Assert.Equal(HotkeyDecision.None, notYetExpired);
        Assert.True(recording);

        time.Advance(TimeSpan.FromSeconds(0.06));
        HotkeyDecision expired = ApplyDecision(machine.ExpirePendingDoubleTap());
        Assert.True(expired.Cancel);
        Assert.True(expired.CancelSilently);
        Assert.Equal(1, silentCancels);
        Assert.Equal(0, loudCancels);
        Assert.False(recording);
        Assert.False(locked);

        // 3. Double-tap Right Alt within 0.35s -> promotes to locked; release keeps listening; flutter < 0.25s ignored; third click stops.
        time.Advance(TimeSpan.FromSeconds(1.0));
        HotkeyDecision dtDown1 = Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(dtDown1.Start);
        Assert.False(dtDown1.PromoteToLocked);
        Assert.Equal(3, starts);

        time.Advance(TimeSpan.FromSeconds(0.08));
        HotkeyDecision dtUp1 = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(dtUp1.ScheduleDoubleTapTimeout);
        Assert.True(dtUp1.SendMaskKey);
        Assert.Equal(3, maskKeys);

        time.Advance(TimeSpan.FromSeconds(0.08));
        HotkeyDecision dtDown2 = Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(dtDown2.PromoteToLocked);
        Assert.False(dtDown2.Start);
        Assert.Equal(1, promotes);
        Assert.True(locked);
        Assert.True(recording);

        time.Advance(TimeSpan.FromSeconds(0.05));
        HotkeyDecision dtUp2 = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.False(dtUp2.Stop);
        Assert.True(dtUp2.SendMaskKey);
        Assert.Equal(4, maskKeys);
        Assert.True(recording && locked);

        // Flutter press 0.09s after lock (< 0.25s) ignored for Stop, still requests mask key before Alt rises.
        time.Advance(TimeSpan.FromSeconds(0.04));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.04));
        HotkeyDecision flutterRelease = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(recording && locked);
        Assert.Equal(1, stops);
        Assert.True(flutterRelease.SendMaskKey);
        Assert.Equal(5, maskKeys);

        // Third tap >= 0.25s after lock stops cleanly; releasing does not schedule or re-start.
        time.Advance(TimeSpan.FromSeconds(0.44));
        HotkeyDecision stopDecision = Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(stopDecision.Stop);
        Assert.Equal(2, stops);
        Assert.False(recording);

        time.Advance(TimeSpan.FromSeconds(0.05));
        HotkeyDecision stopRelease = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.False(stopRelease.ScheduleDoubleTapTimeout);
        Assert.True(stopRelease.SendMaskKey);
        Assert.Equal(6, maskKeys);

        // 4. Esc while processing (sessionActive == true, recording == false) triggers loud cancel and passes through.
        sessionActive = true;
        time.Advance(TimeSpan.FromSeconds(0.35));
        HotkeyDecision escProcessing = Send(Down(VirtualKeys.Escape));
        Assert.True(escProcessing.Cancel);
        Assert.False(escProcessing.CancelSilently);
        Assert.False(escProcessing.Suppress);
        Assert.Equal(1, loudCancels);

        // 5. Hotkey + another key < 0.8s silently cancels when recording, ignored when idle (translated to RightCtrl).
        machine.SelectedHotkey = HotkeyOption.RightCtrl;
        time.Advance(TimeSpan.FromSeconds(1.0));
        Send(Down(VirtualKeys.RightControl, extended: true));
        Assert.Equal(4, starts);
        time.Advance(TimeSpan.FromSeconds(0.2));
        HotkeyDecision chordCancel = Send(Down('Q'));
        Assert.True(chordCancel.Cancel);
        Assert.True(chordCancel.CancelSilently);
        Assert.False(chordCancel.Suppress);
        Assert.Equal(2, silentCancels);
        time.Advance(TimeSpan.FromSeconds(0.05));
        Send(Up(VirtualKeys.RightControl, extended: true));

        recording = false;
        sessionActive = false;
        time.Advance(TimeSpan.FromSeconds(0.85));
        Send(Down('D'));
        Assert.Equal(2, silentCancels);

        // 6. CtrlWin double-tap lock & single hold parity: RightAlt ignored while CtrlWin selected; CtrlWin double-taps, unclicks, and taps again to stop.
        machine.SelectedHotkey = HotkeyOption.CtrlWin;
        time.Advance(TimeSpan.FromSeconds(1.0));
        int startsBeforeCtrlWin = starts;
        Send(Down(VirtualKeys.RightMenu, extended: true));
        Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.Equal(startsBeforeCtrlWin, starts);

        time.Advance(TimeSpan.FromSeconds(0.5));
        Send(Down(VirtualKeys.LeftControl));
        Send(Down(VirtualKeys.LeftWin));
        Assert.Equal(startsBeforeCtrlWin + 1, starts);
        time.Advance(TimeSpan.FromSeconds(0.08));
        Send(Up(VirtualKeys.LeftWin));
        Send(Up(VirtualKeys.LeftControl));
        Assert.Equal(7, maskKeys);

        time.Advance(TimeSpan.FromSeconds(0.10));
        Send(Down(VirtualKeys.LeftControl));
        HotkeyDecision ctrlWinLock = Send(Down(VirtualKeys.LeftWin));
        Assert.True(ctrlWinLock.PromoteToLocked);
        Assert.Equal(2, promotes);
        time.Advance(TimeSpan.FromSeconds(0.06));
        Send(Up(VirtualKeys.LeftWin));
        Send(Up(VirtualKeys.LeftControl));
        Assert.Equal(8, maskKeys);
        Assert.True(recording && locked);

        time.Advance(TimeSpan.FromSeconds(0.4));
        Send(Down(VirtualKeys.LeftControl));
        HotkeyDecision ctrlWinStop = Send(Down(VirtualKeys.LeftWin));
        Assert.True(ctrlWinStop.Stop);
        time.Advance(TimeSpan.FromSeconds(0.05));
        Send(Up(VirtualKeys.LeftWin));
        Send(Up(VirtualKeys.LeftControl));
        Assert.Equal(3, stops);
        Assert.Equal(9, maskKeys);
    }

    /// <summary>
    /// Ports Swift AccessibilityAndHotkeyTests.optionChordCancellationAndHandsFreeShortcuts:
    /// Option+Cmd / Option+Ctrl translated to RightAlt+Ctrl and RightAlt+Shift chord cancellation.
    /// </summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.optionChordCancellationAndHandsFreeShortcuts")]
    public void RightAltCtrlAndShiftChordCancellationMatchesMacOS()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 10, 5, 0, TimeSpan.Zero));
        bool recActive = false;
        int cancels = 0;

        HotkeyStateMachine machine = new(
            HotkeyOption.RightAlt,
            () => recActive,
            () => recActive,
            time);

        HotkeyDecision Send(HotkeyKeyEvent ev)
        {
            HotkeyDecision decision = machine.ProcessKeyEvent(ev);
            if (decision.Start)
            {
                recActive = true;
            }
            else if (decision.Stop)
            {
                recActive = false;
            }
            else if (decision.Cancel)
            {
                recActive = false;
                cancels++;
            }

            return decision;
        }

        // RightAlt starts, Ctrl pressed 0.08s later cancels immediately; releasing both does not restart or emit mask key.
        Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(recActive);

        time.Advance(TimeSpan.FromSeconds(0.08));
        HotkeyDecision ctrlChord = Send(Down(VirtualKeys.LeftControl, scanCode: 0x1D));
        Assert.True(ctrlChord.Cancel);
        Assert.Equal(1, cancels);
        Assert.False(recActive);

        time.Advance(TimeSpan.FromSeconds(0.04));
        HotkeyDecision releaseAltAfterCancel = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.False(releaseAltAfterCancel.SendMaskKey);
        time.Advance(TimeSpan.FromSeconds(0.02));
        Send(Up(VirtualKeys.LeftControl, scanCode: 0x1D));

        // Release RightAlt before pressing Ctrl later -> hands-free recording keeps going!
        time.Advance(TimeSpan.FromSeconds(0.36));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.05));
        HotkeyDecision releaseBeforeCtrl = Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(recActive);
        Assert.True(releaseBeforeCtrl.SendMaskKey);

        time.Advance(TimeSpan.FromSeconds(0.15));
        Send(Down(VirtualKeys.LeftControl, scanCode: 0x1D));
        Send(Up(VirtualKeys.LeftControl, scanCode: 0x1D));
        Assert.Equal(1, cancels);
        Assert.True(recActive);

        // Tap RightCtrl after short tap + tap-back in double-tap window; verify Shift+RightAlt chord cancels.
        time.Advance(TimeSpan.FromSeconds(0.8));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.06));
        Send(Up(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.08));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.04));
        Send(Up(VirtualKeys.RightMenu, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.4));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        Send(Up(VirtualKeys.RightMenu, extended: true));
        Assert.False(recActive);

        time.Advance(TimeSpan.FromSeconds(0.5));
        Send(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(recActive);
        time.Advance(TimeSpan.FromSeconds(0.05));
        HotkeyDecision shiftChord = Send(Down(VirtualKeys.LeftShift));
        Assert.True(shiftChord.Cancel);
        Assert.Equal(2, cancels);
        Assert.False(recActive);
    }

    /// <summary>Verifies every ordering of Left/Right Ctrl and Left/Right Win keys triggers Ctrl+Win and masks Win key-up once per trigger.</summary>
    [Theory]
    [InlineData(VirtualKeys.LeftControl, VirtualKeys.LeftWin, true)]
    [InlineData(VirtualKeys.LeftControl, VirtualKeys.LeftWin, false)]
    [InlineData(VirtualKeys.LeftControl, VirtualKeys.RightWin, true)]
    [InlineData(VirtualKeys.LeftControl, VirtualKeys.RightWin, false)]
    [InlineData(VirtualKeys.RightControl, VirtualKeys.LeftWin, true)]
    [InlineData(VirtualKeys.RightControl, VirtualKeys.LeftWin, false)]
    [InlineData(VirtualKeys.RightControl, VirtualKeys.RightWin, true)]
    [InlineData(VirtualKeys.RightControl, VirtualKeys.RightWin, false)]
    [InlineData(VirtualKeys.Control, VirtualKeys.LeftWin, true)]
    public void CtrlWinSupportsEveryModifierOrderingAndMaskKeyOrdering(int ctrlVk, int winVk, bool ctrlFirst)
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero));
        bool recording = false;
        HotkeyStateMachine machine = new(HotkeyOption.CtrlWin, () => recording, () => recording, time);

        HotkeyDecision firstDown = machine.ProcessKeyEvent(Down(ctrlFirst ? ctrlVk : winVk));
        Assert.False(firstDown.Start);
        Assert.False(firstDown.Suppress);

        HotkeyDecision secondDown = machine.ProcessKeyEvent(Down(ctrlFirst ? winVk : ctrlVk));
        Assert.True(secondDown.Start);
        Assert.False(secondDown.PromoteToLocked);
        Assert.False(secondDown.Suppress);
        Assert.False(secondDown.SendMaskKey);
        recording = true;

        // Repeat down while held must not re-trigger or stop.
        HotkeyDecision repeat = machine.ProcessKeyEvent(Down(winVk));
        Assert.Equal(HotkeyDecision.None, repeat);

        // Release in both orders: mask key requested exactly once on the Win key-up.
        int maskCount = 0;
        HotkeyDecision firstUp = machine.ProcessKeyEvent(Up(ctrlFirst ? winVk : ctrlVk));
        if (firstUp.SendMaskKey)
        {
            maskCount++;
        }

        Assert.False(firstUp.Suppress);
        Assert.Equal(ctrlFirst, firstUp.SendMaskKey);

        HotkeyDecision secondUp = machine.ProcessKeyEvent(Up(ctrlFirst ? ctrlVk : winVk));
        if (secondUp.SendMaskKey)
        {
            maskCount++;
        }

        Assert.False(secondUp.Suppress);
        Assert.Equal(1, maskCount);
        Assert.True(recording);

        // Plain Win tap after release must NOT request a mask key.
        HotkeyDecision plainWinDown = machine.ProcessKeyEvent(Down(winVk));
        HotkeyDecision plainWinUp = machine.ProcessKeyEvent(Up(winVk));
        Assert.False(plainWinDown.Start);
        Assert.False(plainWinDown.Stop);
        Assert.False(plainWinUp.SendMaskKey);
    }

    /// <summary>Verifies flutter guard boundary (&lt; 0.25s ignored, == 0.25s stops) and chord window boundary (0.79s cancels, 0.81s does not) for every option.</summary>
    [Theory]
    [InlineData(HotkeyOption.CtrlWin)]
    [InlineData(HotkeyOption.RightAlt)]
    [InlineData(HotkeyOption.RightCtrl)]
    public void FlutterAndChordBoundariesHoldForAllHotkeyOptions(HotkeyOption option)
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        bool recording = false;
        HotkeyStateMachine machine = new(option, () => recording, () => recording, time);

        void PressTrigger()
        {
            if (option == HotkeyOption.CtrlWin)
            {
                Apply(machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl)));
                Apply(machine.ProcessKeyEvent(Down(VirtualKeys.LeftWin)));
            }
            else if (option == HotkeyOption.RightAlt)
            {
                Apply(machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)));
            }
            else
            {
                Apply(machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)));
            }
        }

        void ReleaseTrigger()
        {
            if (option == HotkeyOption.CtrlWin)
            {
                machine.ProcessKeyEvent(Up(VirtualKeys.LeftWin));
                machine.ProcessKeyEvent(Up(VirtualKeys.LeftControl));
            }
            else if (option == HotkeyOption.RightAlt)
            {
                machine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true));
            }
            else
            {
                machine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));
            }
        }

        void Apply(HotkeyDecision d)
        {
            if (d.Start)
            {
                recording = true;
            }
            else if (d.Stop || d.Cancel)
            {
                recording = false;
            }
        }

        // Double-tap locks -> flutter at 0.249s ignored -> stop at 0.250s succeeds.
        PressTrigger();
        Assert.True(recording);
        time.Advance(TimeSpan.FromMilliseconds(50));
        ReleaseTrigger();

        time.Advance(TimeSpan.FromMilliseconds(80));
        PressTrigger(); // Second tap promotes to Locked
        ReleaseTrigger();
        Assert.True(recording);

        time.Advance(TimeSpan.FromMilliseconds(249));
        PressTrigger();
        Assert.True(recording);
        ReleaseTrigger();

        time.Advance(TimeSpan.FromMilliseconds(1));
        PressTrigger();
        Assert.False(recording);
        ReleaseTrigger();

        // Start -> hold and press another key at 0.79s cancels (e.g. Ctrl+Win+Left / RightAlt+E / RightCtrl+C).
        time.Advance(TimeSpan.FromSeconds(1));
        PressTrigger();
        Assert.True(recording);
        time.Advance(TimeSpan.FromMilliseconds(790));
        HotkeyDecision cancelAt790 = machine.ProcessKeyEvent(Down(0x25 /* VK_LEFT */));
        Apply(cancelAt790);
        Assert.True(cancelAt790.Cancel);
        Assert.False(cancelAt790.Suppress);
        Assert.False(recording);
        ReleaseTrigger();

        // Start -> hold past 0.81s and press another key does NOT cancel.
        time.Advance(TimeSpan.FromSeconds(1));
        PressTrigger();
        Assert.True(recording);
        time.Advance(TimeSpan.FromMilliseconds(810));
        HotkeyDecision noCancelAt810 = machine.ProcessKeyEvent(Down(0x25 /* VK_LEFT */));
        Apply(noCancelAt810);
        Assert.False(noCancelAt810.Cancel);
        Assert.True(recording);
        ReleaseTrigger();
    }

    /// <summary>Verifies AltGr synthetic LCtrl (scan code 0x21D, same timestamp) is ignored while real LCtrl (0x1D) cancels RightAlt.</summary>
    [Fact]
    public void AltGrSyntheticLeftControlIsIgnoredForRightAltAndCtrlWin()
    {
        DateTimeOffset t0 = new(2026, 12, 1, 13, 0, 0, TimeSpan.Zero);
        FakeTimeProvider time = new(t0);
        bool recording = false;
        HotkeyStateMachine machine = new(HotkeyOption.RightAlt, () => recording, () => recording, time);

        // AltGr sends synthetic VK_LCONTROL (0x21D) followed immediately at the same timestamp by VK_RMENU extended.
        HotkeyDecision syntheticDown = machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl, scanCode: 0x21D, ts: t0));
        Assert.Equal(HotkeyDecision.None, syntheticDown);

        HotkeyDecision rightAltDown = machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, scanCode: 0x38, extended: true, ts: t0));
        Assert.True(rightAltDown.Start);
        Assert.False(rightAltDown.PromoteToLocked);
        recording = true;

        // AltGr release sends synthetic VK_LCONTROL (0x21D) followed by VK_RMENU up at same timestamp t1.
        DateTimeOffset t1 = t0.AddMilliseconds(70);
        HotkeyDecision syntheticUp = machine.ProcessKeyEvent(Up(VirtualKeys.LeftControl, scanCode: 0x21D, ts: t1));
        Assert.Equal(HotkeyDecision.None, syntheticUp);

        HotkeyDecision rightAltUp = machine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, scanCode: 0x38, extended: true, ts: t1));
        Assert.True(rightAltUp.SendMaskKey);
        Assert.True(recording);

        // Synthetic LCtrl must also not combine with LWin to trigger CtrlWin.
        recording = false;
        machine.SelectedHotkey = HotkeyOption.CtrlWin;
        HotkeyDecision fakeCtrlInCtrlWin = machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl, scanCode: 0x21D, ts: t1.AddSeconds(1)));
        HotkeyDecision winInCtrlWin = machine.ProcessKeyEvent(Down(VirtualKeys.LeftWin, ts: t1.AddSeconds(1)));
        Assert.Equal(HotkeyDecision.None, fakeCtrlInCtrlWin);
        Assert.False(winInCtrlWin.Start);
    }

    /// <summary>Verifies injected events, non-extended RightAlt/RightCtrl, Esc key-up, pre-held modifiers, and Reset behave cleanly.</summary>
    [Fact]
    public void InjectedEventsNonExtendedKeysPreHeldModifiersAndResetWorkAsExpected()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero));
        bool recording = false;
        bool sessionActive = false;

        // Default constructor uses no-op callbacks and TimeProvider.System safely.
        HotkeyStateMachine defaultMachine = new();
        Assert.Equal(HotkeyDecision.None, defaultMachine.ProcessKeyEvent(Down(VirtualKeys.Escape)));

        HotkeyStateMachine machine = new(HotkeyOption.RightAlt, () => recording, () => sessionActive, time);

        // Injected events (our own SendInput mask key 0xE8 or simulated keystrokes) are completely ignored.
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true, injected: true)));
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.MaskKey, injected: true)));
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Up(VirtualKeys.MaskKey, injected: true)));
        Assert.False(machine.IsHotkeyPhysicallyDown);

        // Non-extended VK_RMENU must not trigger RightAlt.
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: false)));

        // Esc key-up is ignored.
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Up(VirtualKeys.Escape)));

        // Pre-held Ctrl or Shift prevents RightAlt from starting.
        machine.ProcessKeyEvent(Down(VirtualKeys.RightShift));
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightShift));

        // Explicit Shift generic VK also tracks properly and cancels RightAlt when pressed while held.
        HotkeyDecision startOk = machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true));
        Assert.True(startOk.Start);
        recording = true;
        sessionActive = true;
        HotkeyDecision genericShiftCancel = machine.ProcessKeyEvent(Down(VirtualKeys.Shift));
        Assert.True(genericShiftCancel.Cancel);
        recording = false;
        sessionActive = false;
        machine.ProcessKeyEvent(Up(VirtualKeys.Shift));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true));

        // Non-extended VK_RCONTROL and LeftControl ignored for RightCtrl.
        machine.SelectedHotkey = HotkeyOption.RightCtrl;
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: false)));
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl, extended: false)));

        // External recording start (sessionStartTime is null): pressing RightCtrl stops immediately; chord cancels if held.
        recording = true;
        sessionActive = true;
        HotkeyDecision externalStop = machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.True(externalStop.Stop);
        machine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));

        // Switch option mid-hold and Reset() clears hold state.
        recording = false;
        sessionActive = false;
        machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.True(machine.IsHotkeyPhysicallyDown);
        Assert.True(machine.AreTriggerModifiersPressed);
        machine.SelectedHotkey = HotkeyOption.RightCtrl;
        Assert.Equal(HotkeyOption.RightCtrl, machine.SelectedHotkey);
        Assert.True(machine.IsHotkeyPhysicallyDown);
        machine.SelectedHotkey = HotkeyOption.CtrlWin;
        Assert.False(machine.IsHotkeyPhysicallyDown);
        Assert.True(machine.AreTriggerModifiersPressed); // RightCtrl is still physically down
        machine.Reset();
        Assert.False(machine.AreTriggerModifiersPressed);
        machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        Assert.True(machine.AreTriggerModifiersPressed);
        machine.Reset();
        Assert.False(machine.AreTriggerModifiersPressed);

        // Repeat down on RightCtrl while physically held is ignored, and chord during null sessionStartTime cancels.
        machine.SelectedHotkey = HotkeyOption.RightCtrl;
        recording = false;
        Assert.True(machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)).Start);
        recording = true;
        sessionActive = true;
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)));
        // Stop clears _sessionStartTime while key stays physically held; if recording is still true (e.g. tail padding), a chord cancels.
        time.Advance(TimeSpan.FromSeconds(0.06));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.08));
        Assert.True(machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)).PromoteToLocked);
        time.Advance(TimeSpan.FromSeconds(0.04));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));
        time.Advance(TimeSpan.FromSeconds(0.32));
        Assert.True(machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)).Stop);
        Assert.True(machine.ProcessKeyEvent(Down('B')).Cancel);
        machine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));

        // RightAlt held while isSessionActive is false: pressing Ctrl clears hold without emitting Cancel.
        machine.SelectedHotkey = HotkeyOption.RightAlt;
        recording = false;
        sessionActive = false;
        Assert.True(machine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)).Start);
        Assert.True(machine.AreTriggerModifiersPressed);
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down(VirtualKeys.LeftControl, scanCode: 0x1D)));
        Assert.False(machine.IsHotkeyPhysicallyDown);
        machine.ProcessKeyEvent(Up(VirtualKeys.LeftControl, scanCode: 0x1D));
        machine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true));

        // Backward timestamps do not throw and safely obey flutter/chord checks.
        DateTimeOffset later = time.GetUtcNow().AddSeconds(5);
        DateTimeOffset earlier = later.AddSeconds(-1);
        recording = false;
        machine.SelectedHotkey = HotkeyOption.RightCtrl;
        Assert.True(machine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true, ts: later)).Start);
        recording = true;
        Assert.True(machine.ProcessKeyEvent(Down('A', ts: earlier)).Cancel);
        recording = false;

        // Invalid enum value returns None cleanly and AreTriggerModifiersPressed is false.
        machine.SelectedHotkey = (HotkeyOption)99;
        Assert.False(machine.AreTriggerModifiersPressed);
        Assert.Equal(HotkeyDecision.None, machine.ProcessKeyEvent(Down('A')));
    }

    /// <summary>Verifies flutter taps (&lt; 0.25s) still request the 0xE8 mask key for Ctrl+Win and Right Alt, while Right Ctrl never requests one.</summary>
    [Fact]
    public void FlutterTapStillMasksWinAndAltKeyUpAndRightCtrlNeverMasks()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 16, 0, 0, TimeSpan.Zero));
        bool recording = false;

        // 1. CtrlWin short tap + double-tap lock + flutter tap (both Win-first and Ctrl-first releases, plus Ctrl held across flutter).
        HotkeyStateMachine ctrlWinMachine = new(HotkeyOption.CtrlWin, () => recording, () => recording, time);

        ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        HotkeyDecision cwStart = ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftWin));
        Assert.True(cwStart.Start);
        recording = true;
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.True(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftWin)).SendMaskKey);
        Assert.False(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftControl)).SendMaskKey);

        // Second tap within 0.35s locks CtrlWin hands-free.
        time.Advance(TimeSpan.FromMilliseconds(60));
        ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        HotkeyDecision cwLock = ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftWin));
        Assert.True(cwLock.PromoteToLocked);
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.True(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftWin)).SendMaskKey);
        Assert.False(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftControl)).SendMaskKey);

        // Flutter at 0.08s after lock (< 0.25s), release Ctrl first then Win -> Win key-up must still request mask key once.
        time.Advance(TimeSpan.FromMilliseconds(40));
        ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        HotkeyDecision cwFlutter = ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftWin));
        Assert.Equal(HotkeyDecision.None, cwFlutter);
        Assert.True(recording);
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.False(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftControl)).SendMaskKey);
        Assert.True(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftWin)).SendMaskKey);

        // Flutter at 0.16s after lock (< 0.25s) while Ctrl stays held across Win tap -> Win key-up still requests mask key once.
        time.Advance(TimeSpan.FromMilliseconds(40));
        ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        Assert.Equal(HotkeyDecision.None, ctrlWinMachine.ProcessKeyEvent(Down(VirtualKeys.LeftWin)));
        time.Advance(TimeSpan.FromMilliseconds(20));
        Assert.True(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftWin)).SendMaskKey);
        Assert.False(ctrlWinMachine.ProcessKeyEvent(Up(VirtualKeys.LeftControl)).SendMaskKey);

        // 2. RightAlt short tap (< 0.25s) -> Alt key-up masks + awaits double-tap, then 2nd tap locks, then 3rd stops.
        recording = false;
        time.Advance(TimeSpan.FromSeconds(1));
        HotkeyStateMachine rightAltMachine = new(HotkeyOption.RightAlt, () => recording, () => recording, time);
        Assert.True(rightAltMachine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)).Start);
        recording = true;
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.True(rightAltMachine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true)).SendMaskKey);

        time.Advance(TimeSpan.FromMilliseconds(80));
        Assert.True(rightAltMachine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)).PromoteToLocked);
        Assert.True(recording);
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.True(rightAltMachine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true)).SendMaskKey);

        // Flutter at 0.08s after lock (< 0.25s) ignored; still requests mask key on key-up.
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.Equal(HotkeyDecision.None, rightAltMachine.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)));
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.True(rightAltMachine.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true)).SendMaskKey);

        // 3. RightCtrl start, double-tap lock, flutter, hold-release, and stop NEVER request a mask key.
        recording = false;
        time.Advance(TimeSpan.FromSeconds(1));
        HotkeyStateMachine rightCtrlMachine = new(HotkeyOption.RightCtrl, () => recording, () => recording, time);

        HotkeyDecision rcStart = rightCtrlMachine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.True(rcStart.Start);
        Assert.False(rcStart.SendMaskKey);
        recording = true;

        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.False(rightCtrlMachine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true)).SendMaskKey);

        time.Advance(TimeSpan.FromMilliseconds(80));
        HotkeyDecision rcLockDown = rightCtrlMachine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.True(rcLockDown.PromoteToLocked);
        Assert.False(rcLockDown.SendMaskKey);
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.False(rightCtrlMachine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true)).SendMaskKey);

        time.Advance(TimeSpan.FromMilliseconds(60));
        HotkeyDecision rcFlutterDown = rightCtrlMachine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.Equal(HotkeyDecision.None, rcFlutterDown);
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.False(rightCtrlMachine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true)).SendMaskKey);

        time.Advance(TimeSpan.FromMilliseconds(150));
        HotkeyDecision rcStopDown = rightCtrlMachine.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true));
        Assert.True(rcStopDown.Stop);
        Assert.False(rcStopDown.SendMaskKey);
        recording = false;
        time.Advance(TimeSpan.FromMilliseconds(40));
        Assert.False(rightCtrlMachine.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true)).SendMaskKey);
    }

    /// <summary>Verifies OS auto-repeat events after a chord cancellation do not re-trigger dictation while modifiers stay physically held.</summary>
    [Fact]
    public void KeyAutoRepeatAfterChordCancelDoesNotRetriggerWhileModifiersStayDown()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 16, 30, 0, TimeSpan.Zero));
        bool recording = false;

        // Ctrl+Win+Left cancels virtual desktop switch; holding Ctrl+Win past repeat threshold must not restart.
        HotkeyStateMachine ctrlWin = new(HotkeyOption.CtrlWin, () => recording, () => recording, time);
        ctrlWin.ProcessKeyEvent(Down(VirtualKeys.LeftControl));
        Assert.True(ctrlWin.ProcessKeyEvent(Down(VirtualKeys.LeftWin)).Start);
        recording = true;

        time.Advance(TimeSpan.FromMilliseconds(80));
        Assert.True(ctrlWin.ProcessKeyEvent(Down(0x25 /* VK_LEFT */)).Cancel);
        recording = false;

        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(HotkeyDecision.None, ctrlWin.ProcessKeyEvent(Down(VirtualKeys.LeftWin)));
        Assert.Equal(HotkeyDecision.None, ctrlWin.ProcessKeyEvent(Down(VirtualKeys.LeftControl)));

        ctrlWin.ProcessKeyEvent(Up(VirtualKeys.LeftWin));
        Assert.True(ctrlWin.ProcessKeyEvent(Down(VirtualKeys.LeftWin)).Start);
        recording = true;
        ctrlWin.ProcessKeyEvent(Up(VirtualKeys.LeftWin));
        ctrlWin.ProcessKeyEvent(Up(VirtualKeys.LeftControl));

        // RightAlt+E chord cancel followed by RightAlt auto-repeat does not restart until released.
        recording = false;
        HotkeyStateMachine rightAlt = new(HotkeyOption.RightAlt, () => recording, () => recording, time);
        Assert.True(rightAlt.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)).Start);
        recording = true;
        time.Advance(TimeSpan.FromMilliseconds(80));
        Assert.True(rightAlt.ProcessKeyEvent(Down('E')).Cancel);
        recording = false;
        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(HotkeyDecision.None, rightAlt.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)));
        rightAlt.ProcessKeyEvent(Up(VirtualKeys.RightMenu, extended: true));
        Assert.True(rightAlt.ProcessKeyEvent(Down(VirtualKeys.RightMenu, extended: true)).Start);

        // RightCtrl+C chord cancel followed by RightCtrl auto-repeat does not restart until released.
        recording = false;
        HotkeyStateMachine rightCtrl = new(HotkeyOption.RightCtrl, () => recording, () => recording, time);
        Assert.True(rightCtrl.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)).Start);
        recording = true;
        time.Advance(TimeSpan.FromMilliseconds(80));
        Assert.True(rightCtrl.ProcessKeyEvent(Down('C')).Cancel);
        recording = false;
        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(HotkeyDecision.None, rightCtrl.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)));
        rightCtrl.ProcessKeyEvent(Up(VirtualKeys.RightControl, extended: true));
        Assert.True(rightCtrl.ProcessKeyEvent(Down(VirtualKeys.RightControl, extended: true)).Start);
    }
}
