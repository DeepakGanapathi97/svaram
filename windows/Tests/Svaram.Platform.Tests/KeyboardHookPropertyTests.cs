using FsCheck.Xunit;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Property tests verifying KeyboardHook raw Win32 conversion and state-machine invariants across arbitrary inputs.</summary>
public sealed class KeyboardHookPropertyTests
{
    private static readonly uint[] CandidateMessages =
    [
        RawLowLevelKeyEvent.WmKeyDown,
        RawLowLevelKeyEvent.WmKeyUp,
        RawLowLevelKeyEvent.WmSysKeyDown,
        RawLowLevelKeyEvent.WmSysKeyUp,
        0x0102, // WM_CHAR (ignored)
        0u,
    ];

    private static readonly int[] CandidateVirtualKeys =
    [
        VirtualKeys.LeftControl,
        VirtualKeys.RightControl,
        VirtualKeys.Control,
        VirtualKeys.LeftWin,
        VirtualKeys.RightWin,
        VirtualKeys.LeftMenu,
        VirtualKeys.RightMenu,
        VirtualKeys.Menu,
        VirtualKeys.LeftShift,
        VirtualKeys.RightShift,
        VirtualKeys.Shift,
        VirtualKeys.Escape,
        VirtualKeys.MaskKey,
        'A',
        0x25,
    ];

    /// <summary>Verifies arbitrary KBDLLHOOKSTRUCT streams convert deterministically, never throw, and uphold HotkeyStateMachine invariants.</summary>
    [Property(MaxTest = 1000)]
    public void ArbitraryHookEventStreamsAreDeterministicAndPreserveInvariants(byte optionSeed, byte[]? rawSteps)
    {
        HotkeyOption option = HotkeyOptionExtensions.AllCases[optionSeed % HotkeyOptionExtensions.AllCases.Count];
        byte[] steps = rawSteps ?? [];

        (List<HotkeyDecision> run1, List<HotkeyDecision> run2) = (RunStream(option, steps), RunStream(option, steps));
        Assert.Equal(run1, run2);
    }

    private static List<HotkeyDecision> RunStream(HotkeyOption option, byte[] steps)
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero));
        bool recording = false;
        bool sessionActive = false;
        int openStarts = 0;

        HotkeyStateMachine machine = new(option, () => recording, () => sessionActive, time);
        List<HotkeyDecision> decisions = new(steps.Length / 3 + 1);
        uint tickMs = 0xFFFF_FF00; // Start near 32-bit tick wraparound to stress wrap safety.

        for (int i = 0; i < steps.Length; i += 3)
        {
            byte msgByte = steps[i];
            byte vkByte = i + 1 < steps.Length ? steps[i + 1] : (byte)0;
            byte flagByte = i + 2 < steps.Length ? steps[i + 2] : (byte)0;

            int nCode = (flagByte & 1) != 0 ? -1 : RawLowLevelKeyEvent.HcAction;
            uint wParam = CandidateMessages[msgByte % CandidateMessages.Length];
            int vk = CandidateVirtualKeys[vkByte % CandidateVirtualKeys.Length];
            uint flags = 0;
            if ((flagByte & 2) != 0) flags |= RawLowLevelKeyEvent.LlkhfExtended;
            if ((flagByte & 4) != 0) flags |= RawLowLevelKeyEvent.LlkhfInjected;
            if ((flagByte & 8) != 0) flags |= RawLowLevelKeyEvent.LlkhfLowerIlInjected;
            if (wParam is RawLowLevelKeyEvent.WmKeyUp or RawLowLevelKeyEvent.WmSysKeyUp)
            {
                flags |= RawLowLevelKeyEvent.LlkhfUp;
            }

            uint scanCode = (flagByte & 16) != 0 ? (uint)VirtualKeys.AltGrSyntheticLeftControlScanCode : 0x1Du;
            uint deltaMs = (uint)(((flagByte >> 5) & 0x07) * 55);
            tickMs = unchecked(tickMs + deltaMs);
            time.Advance(TimeSpan.FromMilliseconds(deltaMs));

            RawLowLevelKeyEvent raw = new(unchecked((uint)vk), scanCode, flags, tickMs, 0);
            bool converted = KeyboardHook.TryConvertKeyEvent(
                nCode,
                wParam,
                in raw,
                time.GetUtcNow(),
                acceptedTestExtraInfo: null,
                out HotkeyKeyEvent keyEvent);

            if (nCode < 0 || wParam is not (RawLowLevelKeyEvent.WmKeyDown or RawLowLevelKeyEvent.WmKeyUp or RawLowLevelKeyEvent.WmSysKeyDown or RawLowLevelKeyEvent.WmSysKeyUp))
            {
                Assert.False(converted);
                continue;
            }

            Assert.True(converted);
            HotkeyDecision decision = machine.ProcessKeyEvent(keyEvent);
            decisions.Add(decision);

            if ((flags & (RawLowLevelKeyEvent.LlkhfInjected | RawLowLevelKeyEvent.LlkhfLowerIlInjected)) != 0)
            {
                Assert.Equal(HotkeyDecision.None, decision);
                continue;
            }

            if (option == HotkeyOption.RightCtrl)
            {
                Assert.False(decision.SendMaskKey);
            }

            if (vk == VirtualKeys.Escape)
            {
                Assert.False(decision.Suppress);
            }

            if (decision.Cancel || decision.Stop)
            {
                Assert.Equal(1, openStarts);
                openStarts--;
                recording = false;
                sessionActive = false;
            }

            if (decision.Start)
            {
                Assert.Equal(0, openStarts);
                openStarts++;
                recording = true;
                sessionActive = true;
            }
        }

        return decisions;
    }
}
