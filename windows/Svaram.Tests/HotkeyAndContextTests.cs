using System;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Tests;

public class HotkeyAndContextTests
{
    [Fact]
    public void HotkeyStateMachine_EnforcesHandsFreeToggleAndFlutterDebounce()
    {
        var fsm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        DateTimeOffset t0 = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(HotkeyAction.StartRecording, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, true, true, false, false, false, t0));
        Assert.Equal(HotkeyAction.RequestAltMenuMask, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, false, true, false, true, true, t0.AddMilliseconds(90)));

        // Bounce within < 250ms while recording should be ignored
        Assert.Equal(HotkeyAction.None, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, true, true, false, true, true, t0.AddMilliseconds(180)));
        Assert.Equal(HotkeyAction.RequestAltMenuMask, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, false, true, false, true, true, t0.AddMilliseconds(210)));

        // Second tap after debounce stops recording cleanly
        Assert.Equal(HotkeyAction.StopRecording, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, true, true, false, true, true, t0.AddMilliseconds(1200)));
    }

    [Fact]
    public void HotkeyStateMachine_HandlesAltGrWithoutFalseCancellation()
    {
        var fsm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.RightAlt };
        DateTimeOffset t0 = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

        // Windows AltGr sends synthetic LControl 2ms before RMenu
        Assert.Equal(HotkeyAction.None, fsm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, true, false, false, false, false, t0));
        Assert.Equal(HotkeyAction.StartRecording, fsm.ProcessKeyEvent(HotkeyStateMachine.VkRMenu, true, true, false, false, false, t0.AddMilliseconds(2)));
    }

    [Fact]
    public void HotkeyStateMachine_CancelsDuringProcessingOnEscapeAndUnwedgesCtrlSpace()
    {
        var fsm = new HotkeyStateMachine { SelectedHotkey = HotkeyOption.CtrlSpace };
        DateTimeOffset t0 = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

        // Ctrl down + Space down starts
        Assert.Equal(HotkeyAction.None, fsm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, true, false, false, false, false, t0));
        Assert.Equal(HotkeyAction.StartRecording, fsm.ProcessKeyEvent(HotkeyStateMachine.VkSpace, true, false, false, false, false, t0.AddMilliseconds(40)));

        // User releases Ctrl BEFORE Space (must NOT wedge trigger state)
        Assert.Equal(HotkeyAction.None, fsm.ProcessKeyEvent(HotkeyStateMachine.VkLControl, false, false, false, true, true, t0.AddMilliseconds(120)));
        Assert.Equal(HotkeyAction.None, fsm.ProcessKeyEvent(HotkeyStateMachine.VkSpace, false, false, false, true, true, t0.AddMilliseconds(160)));

        // Escape while Processing (isCurrentlyRecording == false, isSessionActive == true) cancels!
        Assert.Equal(HotkeyAction.CancelRecording, fsm.ProcessKeyEvent(HotkeyStateMachine.VkEscape, true, false, false, false, true, t0.AddMilliseconds(500)));
    }

    [Fact]
    public void ActiveAppContext_AvoidsObsidianDiaFalseMatchAndInfersBrowserTabs()
    {
        var obsidian = new ActiveAppContext("Obsidian", "obsidian", "General", "Daily Notes");
        Assert.False(obsidian.IsBrowserApp);

        var chromePr = new ActiveAppContext("Google Chrome", "chrome", "General", "Pull Request #42 · svaram");
        Assert.True(chromePr.IsBrowserApp);
        Assert.Equal("Code / IDE", chromePr.EffectiveCategory);
        Assert.Contains("Browser Tab: Pull Request #42", chromePr.InferredSurface);

        var terminal = new ActiveAppContext("Windows Terminal", "WindowsTerminal");
        Assert.True(terminal.IsTerminalProcess);
    }

    [Fact]
    public void ContextSanitizer_BalancesSurroundingTextWithoutSplittingSurrogatePairs()
    {
        string prefix = new('A', 499);
        string emoji = "🚀"; // 2 UTF-16 code units spanning 499..500
        string suffix = new('B', 900);
        string full = prefix + emoji + suffix;

        string snippet = ContextSanitizer.ExtractBalancedSurroundingText(full, selectedLocationUtf16: 1000, selectedLengthUtf16: 0, maxBeforeUtf16: 500, maxAfterUtf16: 350, maxTotalUtf16: 900);
        Assert.DoesNotContain('\uD83D'.ToString(), snippet); // No orphan high surrogate
        Assert.StartsWith("... ", snippet);
    }
}
