using FsCheck.Xunit;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Property tests verifying HotkeyStateMachine invariants across arbitrary event streams.</summary>
public sealed class HotkeyStateMachinePropertyTests
{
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
        0x25, // VK_LEFT
    ];

    /// <summary>Verifies random event streams never throw, never emit Stop without a prior Start, and Start/Stop alternate.</summary>
    [Property(MaxTest = 1000)]
    public void RandomEventStreamsNeverThrowAndEnforceStartStopAlternation(byte optionSeed, byte[]? rawSteps)
    {
        HotkeyOption option = HotkeyOptionExtensions.AllCases[optionSeed % HotkeyOptionExtensions.AllCases.Count];
        byte[] steps = rawSteps ?? [];

        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        bool recording = false;
        bool sessionActive = false;
        int unclosedStarts = 0;

        HotkeyStateMachine machine = new(
            option,
            () => recording,
            () => sessionActive,
            time);

        for (int i = 0; i < steps.Length; i += 2)
        {
            byte vkSelector = steps[i];
            byte flagsByte = i + 1 < steps.Length ? steps[i + 1] : (byte)0;

            int vk = CandidateVirtualKeys[vkSelector % CandidateVirtualKeys.Length];
            bool isDown = (flagsByte & 1) == 0;
            bool isExtended = (flagsByte & 2) != 0;
            bool isInjected = (flagsByte & 4) != 0;
            int scanCode = (flagsByte & 8) != 0 ? VirtualKeys.AltGrSyntheticLeftControlScanCode : 0x1D;
            int advanceMs = ((flagsByte >> 4) & 0x0F) * 60;
            if (advanceMs > 0)
            {
                time.Advance(TimeSpan.FromMilliseconds(advanceMs));
            }

            HotkeyKeyEvent keyEvent = new(vk, scanCode, isExtended, isInjected, isDown);
            HotkeyDecision decision = machine.ProcessKeyEvent(keyEvent);

            if (isInjected)
            {
                Assert.Equal(HotkeyDecision.None, decision);
                continue;
            }

            if (vk == VirtualKeys.Escape)
            {
                Assert.False(decision.Suppress);
            }

            if (option == HotkeyOption.RightCtrl)
            {
                Assert.False(decision.SendMaskKey);
            }

            if (decision.Cancel)
            {
                Assert.False(decision.Stop);
                Assert.True(sessionActive);
                Assert.Equal(1, unclosedStarts);
                unclosedStarts--;
                recording = false;
                sessionActive = false;
            }

            if (decision.Stop)
            {
                Assert.False(decision.Start);
                Assert.False(decision.Cancel);
                Assert.False(decision.PromoteToLocked);
                Assert.True(recording);
                Assert.Equal(1, unclosedStarts);
                unclosedStarts--;
                recording = false;
                sessionActive = false;
            }

            if (decision.Start)
            {
                Assert.False(decision.Stop);
                Assert.False(decision.PromoteToLocked);
                Assert.False(recording);
                Assert.Equal(0, unclosedStarts);
                unclosedStarts++;
                recording = true;
                sessionActive = true;
            }

            if (decision.PromoteToLocked)
            {
                Assert.False(decision.Start);
                Assert.False(decision.Stop);
                Assert.False(decision.Cancel);
                Assert.True(recording || sessionActive);
                Assert.Equal(1, unclosedStarts);
            }
        }
    }
}
