using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies KeyboardHook event conversion, decision plumbing, dispatcher marshaling, health recovery, and parity with macOS GlobalHotkeyService.</summary>
public sealed class KeyboardHookTests
{
    private static RawLowLevelKeyEvent Raw(
        int vk,
        int scanCode = 0,
        uint flags = 0,
        uint timeMs = 0,
        nuint extraInfo = 0) =>
        new(
            unchecked((uint)vk),
            unchecked((uint)scanCode),
            flags,
            timeMs,
            extraInfo);

    /// <summary>
    /// Ports AccessibilityAndHotkeyTests.globalHotkeyStateMachine end-to-end through KeyboardHook:
    /// raw Win32 message conversion, flutter guard, Esc guard, chord cancellation, 0xE8 mask key, and passthrough.
    /// </summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AccessibilityAndHotkeyTests.globalHotkeyStateMachine")]
    public async Task GlobalHotkeyFlowThroughKeyboardHookMatchesMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        bool sessionActive = false;
        int starts = 0;
        int promotes = 0;
        int stops = 0;
        int cancels = 0;

        using KeyboardHook hook = new(
            backend,
            HotkeyOption.RightAlt,
            dispatcher.Enqueue,
            time);

        hook.StartRequested += (_, _) =>
        {
            recording = true;
            sessionActive = true;
            starts++;
        };
        hook.PromoteToLockedRequested += (_, _) => promotes++;
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            sessionActive = false;
            stops++;
        };
        hook.CancelRequested += (_, _) =>
        {
            recording = false;
            sessionActive = false;
            cancels++;
        };

        hook.StartMonitoring(() => recording, () => sessionActive);
        dispatcher.Drain();
        Assert.Equal(KeyboardHookState.Installed, hook.HookStatus.State);
        Assert.True(hook.HookStatus.IsInstalled);

        // Esc when idle must not cancel (BUG-02) and must never be swallowed.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.Escape, scanCode: 0x01, timeMs: 1000),
            ct));
        dispatcher.Drain();
        Assert.Equal(0, cancels);

        // Left Alt ignored while Right Alt selected.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.LeftMenu, scanCode: 0x38, flags: 0, timeMs: 1020),
            ct));
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 1050),
            ct));
        dispatcher.Drain();
        Assert.Equal(0, starts);

        // Tap Right Alt (WM_SYSKEYDOWN + LLKHF_EXTENDED) -> starts PTT; double-tap within 0.35s promotes to locked;
        // flutter < 0.25s ignored; third click stops cleanly; release sends 0xE8 mask key.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1100),
            ct));
        dispatcher.Drain();
        Assert.Equal(1, starts);
        Assert.Equal(0, promotes);
        Assert.True(recording);
        Assert.True(hook.AreTriggerModifiersDown);

        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1180),
            ct));
        dispatcher.Drain();
        Assert.True(recording);
        Assert.Equal(0, stops);
        Assert.False(hook.AreTriggerModifiersDown);
        Assert.Single(backend.SentMaskKeys);
        Assert.Equal((ushort)VirtualKeys.MaskKey, backend.SentMaskKeys[0].VirtualKey);

        // Second tap at +40ms (1220ms) within double-tap window locks hands-free.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1220),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1260),
            ct);
        dispatcher.Drain();
        Assert.True(recording);
        Assert.Equal(1, promotes);
        Assert.Equal(0, stops);
        Assert.Equal(2, backend.SentMaskKeys.Count);

        // Flutter press at 1300ms (< 0.25s after lock) ignored for Stop.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1300),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1340),
            ct);
        dispatcher.Drain();
        Assert.True(recording);
        Assert.Equal(0, stops);
        Assert.Equal(3, backend.SentMaskKeys.Count);

        // Next click at 1700ms (>= 0.25s after lock) stops; release sends mask key.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1700),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, stops);
        Assert.False(recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1750),
            ct);
        dispatcher.Drain();
        Assert.Equal(4, backend.SentMaskKeys.Count);

        // Esc while active session cancels and passes through.
        sessionActive = true;
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.Escape, scanCode: 0x01, timeMs: 2100),
            ct));
        dispatcher.Drain();
        Assert.Equal(1, cancels);

        // Switch to RightCtrl: chord within 0.8s cancels; idle key does not; never sends mask key.
        hook.SelectedHotkey = HotkeyOption.RightCtrl;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 3100),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, starts);

        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw('Q', scanCode: 0x10, timeMs: 3300),
            ct));
        dispatcher.Drain();
        Assert.Equal(2, cancels);
        Assert.False(recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 3350),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw('D', scanCode: 0x20, timeMs: 4200),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, cancels);
        Assert.Equal(4, backend.SentMaskKeys.Count);

        // Switch to CtrlWin: RightAlt ignored; Ctrl+Win hold stops on release and masks Win key-up cleanly.
        hook.SelectedHotkey = HotkeyOption.CtrlWin;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 5200),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 5250),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, starts);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 5700),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 5710),
            ct);
        dispatcher.Drain();
        Assert.Equal(3, starts);
        Assert.True(recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 6010),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 6020),
            ct);
        dispatcher.Drain();
        Assert.Equal(5, backend.SentMaskKeys.Count);
        Assert.Equal(2, stops);
        Assert.False(recording);

        // Quick double-tap Ctrl+Win promotes to locked, then third click stops.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 6200),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 6210),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 6260),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 6270),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 6340),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 6350),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 6400),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 6410),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, promotes);
        Assert.True(recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 6800),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 6810),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, scanCode: 0x5B, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 6850),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 6860),
            ct);
        dispatcher.Drain();
        Assert.Equal(3, stops);
        Assert.False(recording);
        Assert.Equal(8, backend.SentMaskKeys.Count);
    }

    /// <summary>
    /// Ports AccessibilityAndHotkeyTests.optionChordCancellationAndHandsFreeShortcuts through KeyboardHook.
    /// </summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AccessibilityAndHotkeyTests.optionChordCancellationAndHandsFreeShortcuts")]
    public async Task OptionChordAndHandsFreeShortcutsThroughKeyboardHookMatchesMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 10, 5, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        int cancels = 0;

        using KeyboardHook hook = new(backend, HotkeyOption.RightAlt, dispatcher.Enqueue, time);
        hook.StartRequested += (_, _) => recording = true;
        hook.StopRequested += (_, _) => recording = false;
        hook.CancelRequested += (_, _) =>
        {
            recording = false;
            cancels++;
        };

        hook.StartMonitoring(() => recording, () => recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1000),
            ct);
        dispatcher.Drain();
        Assert.True(recording);

        // Real LCtrl (0x1D) while holding RightAlt cancels without sending mask key.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 1080),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, cancels);
        Assert.False(recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1120),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 1140),
            ct);
        dispatcher.Drain();
        Assert.Empty(backend.SentMaskKeys);

        // Releasing RightAlt before pressing Ctrl keeps hands-free recording active.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended, timeMs: 1500),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, scanCode: 0x38, flags: RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 1550),
            ct);
        dispatcher.Drain();
        Assert.True(recording);
        Assert.Single(backend.SentMaskKeys);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, timeMs: 1700),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, scanCode: 0x1D, flags: RawLowLevelKeyEvent.LlkhfUp, timeMs: 1720),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, cancels);
        Assert.True(recording);
    }

    /// <summary>Ports PipelineReliabilityTests.escIgnoredWhileProcessing through KeyboardHook.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "PipelineReliabilityTests.escIgnoredWhileProcessing")]
    public async Task EscIgnoredWhileProcessingThroughKeyboardHookMatchesMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 10, 10, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        bool sessionActive = false;
        int cancels = 0;

        using KeyboardHook hook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time);
        hook.CancelRequested += (_, _) =>
        {
            recording = false;
            sessionActive = false;
            cancels++;
        };

        hook.StartMonitoring(() => recording, () => sessionActive);

        // While processing (not recording and not listening), Esc must not cancel.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.Escape, scanCode: 0x01, timeMs: 100),
            ct));
        dispatcher.Drain();
        Assert.Equal(0, cancels);

        // While listening, Esc cancels and passes through.
        sessionActive = true;
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.Escape, scanCode: 0x01, timeMs: 200),
            ct));
        dispatcher.Drain();
        Assert.Equal(1, cancels);
        Assert.False(sessionActive);
    }

    /// <summary>Verifies KBDLLHOOKSTRUCT conversion across message types, flags, nCode guards, and AltGr synthetic scan codes.</summary>
    [Fact]
    public void EventConversionMapsAllKbdllhookstructFieldsAndMessageTypes()
    {
        DateTimeOffset ts = new(2026, 12, 2, 11, 0, 0, TimeSpan.Zero);

        Assert.False(KeyboardHook.TryConvertKeyEvent(-1, RawLowLevelKeyEvent.WmKeyDown, Raw(VirtualKeys.LeftWin), ts, null, out _));
        Assert.False(KeyboardHook.TryConvertKeyEvent(1, RawLowLevelKeyEvent.WmKeyDown, Raw(VirtualKeys.LeftWin), ts, null, out _));
        Assert.False(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, 0x0102 /* WM_CHAR */, Raw('A'), ts, null, out _));

        RawLowLevelKeyEvent altGrLctrl = Raw(VirtualKeys.LeftControl, VirtualKeys.AltGrSyntheticLeftControlScanCode, 0, 42);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyDown, in altGrLctrl, ts, null, out HotkeyKeyEvent convertedAltGr));
        Assert.Equal(VirtualKeys.LeftControl, convertedAltGr.VirtualKey);
        Assert.Equal(VirtualKeys.AltGrSyntheticLeftControlScanCode, convertedAltGr.ScanCode);
        Assert.False(convertedAltGr.IsExtended);
        Assert.False(convertedAltGr.IsInjected);
        Assert.True(convertedAltGr.IsKeyDown);
        Assert.Equal(ts, convertedAltGr.Timestamp);

        RawLowLevelKeyEvent sysDownExtended = Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended, 99);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmSysKeyDown, in sysDownExtended, ts, null, out HotkeyKeyEvent convertedRightAlt));
        Assert.True(convertedRightAlt.IsExtended);
        Assert.False(convertedRightAlt.IsInjected);
        Assert.True(convertedRightAlt.IsKeyDown);

        RawLowLevelKeyEvent sysUpInjected = Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfInjected | RawLowLevelKeyEvent.LlkhfUp, 120);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmSysKeyUp, in sysUpInjected, ts, null, out HotkeyKeyEvent convertedUpInjected));
        Assert.True(convertedUpInjected.IsExtended);
        Assert.True(convertedUpInjected.IsInjected);
        Assert.False(convertedUpInjected.IsKeyDown);

        RawLowLevelKeyEvent lowerIl = Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfLowerIlInjected, 130);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyUp, in lowerIl, ts, null, out HotkeyKeyEvent convertedLowerIl));
        Assert.True(convertedLowerIl.IsInjected);
        Assert.False(convertedLowerIl.IsKeyDown);

        // Test sentinel accepts non-mask injected event ONLY when acceptedTestExtraInfo matches, and NEVER accepts 0xE8 mask key.
        const nuint testTag = 0x12345678;
        RawLowLevelKeyEvent testInjected = Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfInjected, 140, testTag);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyDown, in testInjected, ts, testTag, out HotkeyKeyEvent acceptedSynthetic));
        Assert.False(acceptedSynthetic.IsInjected);

        RawLowLevelKeyEvent maskInjected = Raw(VirtualKeys.MaskKey, 0, RawLowLevelKeyEvent.LlkhfInjected, 141, testTag);
        Assert.True(KeyboardHook.TryConvertKeyEvent(RawLowLevelKeyEvent.HcAction, RawLowLevelKeyEvent.WmKeyDown, in maskInjected, ts, testTag, out HotkeyKeyEvent rejectedMask));
        Assert.True(rejectedMask.IsInjected);
    }

    /// <summary>Verifies 32-bit KBDLLHOOKSTRUCT.time wraparound (49.7 days), zero-delta events, and FakeTimeProvider clock fallback.</summary>
    [Fact(Timeout = 5000)]
    public async Task TickTimestampConversionHandlesWraparoundAndZeroDelta()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        int starts = 0;
        int stops = 0;

        using KeyboardHook hook = new(backend, HotkeyOption.RightCtrl, dispatcher.Enqueue, time);
        hook.StartRequested += (_, _) =>
        {
            recording = true;
            starts++;
        };
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            stops++;
        };

        hook.StartMonitoring(() => recording, () => recording);

        // Start right before uint.MaxValue wraparound (0xFFFFFFB0).
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, timeMs: 0xFFFFFFB0),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 0xFFFFFFD0),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, starts);

        // Quick second tap across 0xFFFFFFFF -> 0x00000010 (delta = 96ms within double-tap window) locks hands-free without negative jump.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, timeMs: 0x00000010),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 0x00000030),
            ct);
        dispatcher.Drain();
        Assert.Equal(0, stops);

        // Flutter press at 0x000000C0 (176ms < 250ms after lock at 0x00000010) is ignored; advancing past 250ms stops cleanly.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, timeMs: 0x000000C0),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 0x000000E0),
            ct);
        dispatcher.Drain();
        Assert.Equal(0, stops);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, timeMs: 0x00000120),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 0x00000140),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, stops);

        // Also works with hold >= 250ms when tick time stays 0 and FakeTimeProvider advances.
        time.Advance(TimeSpan.FromSeconds(1));
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, timeMs: 0),
            ct);
        time.Advance(TimeSpan.FromMilliseconds(300));
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, timeMs: 0),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, starts);
        Assert.Equal(2, stops);
    }

    /// <summary>Verifies AltGr synthetic LCtrl (0x21D) + RightAlt does not trigger CtrlWin or cancel RightAlt.</summary>
    [Fact(Timeout = 5000)]
    public async Task AltGrSyntheticLeftControlPassesThroughAndDoesNotTriggerOrCancel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 13, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        int starts = 0;
        int cancels = 0;

        using KeyboardHook hook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time);
        hook.StartRequested += (_, _) =>
        {
            recording = true;
            starts++;
        };
        hook.CancelRequested += (_, _) =>
        {
            recording = false;
            cancels++;
        };

        hook.StartMonitoring(() => recording, () => recording);

        // AltGr press followed by LeftWin must not combine to trigger CtrlWin.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, VirtualKeys.AltGrSyntheticLeftControlScanCode, 0, 500),
            ct));
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended, 500),
            ct));
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended, 510),
            ct));
        dispatcher.Drain();
        Assert.Equal(0, starts);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 520),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, VirtualKeys.AltGrSyntheticLeftControlScanCode, RawLowLevelKeyEvent.LlkhfUp, 530),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 530),
            ct);

        // Under RightAlt mode, synthetic LCtrl emitted with RightAlt must not cancel RightAlt.
        hook.SelectedHotkey = HotkeyOption.RightAlt;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, VirtualKeys.AltGrSyntheticLeftControlScanCode, 0, 1000),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended, 1000),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, starts);
        Assert.Equal(0, cancels);
    }

    /// <summary>Verifies 0xE8 mask key is sent via SendInput on Win/Alt release, ignored on return, handles UIPI SendInput failure, and swallows only when Suppress is true.</summary>
    [Fact(Timeout = 5000)]
    public async Task MaskKeySwallowAndSendInputFailureAreHandledCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();
        List<KeyboardHookLogEvent> logs = [];

        bool recording = false;
        int starts = 0;
        bool forceSuppressNext = false;

        using KeyboardHook hook = new(
            backend,
            HotkeyOption.CtrlWin,
            dispatcher.Enqueue,
            time,
            logs.Add,
            decisionEvaluator: (_, d) => forceSuppressNext ? d with { Suppress = true } : d);

        hook.StartRequested += (_, _) =>
        {
            recording = true;
            starts++;
        };

        hook.StartMonitoring(() => recording, () => recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 100),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended, 110),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, starts);

        // Win release sends 0xE8 mask key; FakeKeyboardHookBackend echoes it back synchronously and KeyboardHook ignores it.
        backend.SendMaskKeyResult = false;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 150),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, 0x1D, RawLowLevelKeyEvent.LlkhfUp, 160),
            ct);
        dispatcher.Drain();

        Assert.Single(backend.SentMaskKeys);
        Assert.Equal(KeyboardHook.MaskKeyExtraInfo, backend.SentMaskKeys[0].ExtraInfo);
        Assert.Contains(logs, l => l.EventName == "mask_key_failed");

        // Swallow happens ONLY when decision.Suppress is true.
        forceSuppressNext = true;
        Assert.True(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw('Z', 0x2C, 0, 1200),
            ct));

        forceSuppressNext = false;
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw('Z', 0x2C, 0, 1250),
            ct));
    }

    /// <summary>Verifies events dispatch on the State dispatcher off the hook thread in strict FIFO order without locks held across State callbacks.</summary>
    [Fact(Timeout = 5000)]
    public async Task LifecycleEventsDispatchOnStateDispatcherWithoutHoldingLocks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 14, 30, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();

        bool recording = false;
        List<string> orderedEvents = [];
        int callbackThreadId = -1;

        using KeyboardHook hook = new(backend, HotkeyOption.RightCtrl, dispatcher.Enqueue, time);
        hook.StartRequested += (_, _) =>
        {
            Assert.NotEqual(backend.LoopManagedThreadId, Environment.CurrentManagedThreadId);
            // Reentrant read/write back into KeyboardHook must never deadlock.
            _ = hook.HookStatus;
            _ = hook.AreTriggerModifiersDown;
            recording = true;
            orderedEvents.Add("start");
        };
        hook.PromoteToLockedRequested += (_, _) => orderedEvents.Add("promote");
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            orderedEvents.Add("stop");
        };

        hook.StartMonitoring(
            isRecording: () =>
            {
                callbackThreadId = Environment.CurrentManagedThreadId;
                _ = hook.SelectedHotkey;
                _ = hook.HookStatus;
                return recording;
            },
            isSessionActive: () => recording);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 100),
            ct);

        Assert.Equal(backend.LoopManagedThreadId, callbackThreadId);
        // Events must be queued on dispatcher, not executed synchronously inside the hook callback.
        Assert.Empty(orderedEvents);

        dispatcher.Drain();
        Assert.Equal(["start"], orderedEvents);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 150),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 220),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 260),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 500),
            ct);
        dispatcher.Drain();
        Assert.Equal(["start", "promote", "stop"], orderedEvents);
    }

    /// <summary>Verifies fallback FIFO dispatcher and SynchronizationContext capture when no explicit dispatcher delegate is provided.</summary>
    [Fact(Timeout = 5000)]
    public async Task FallbackDispatcherAndSyncContextDispatchAsynchronouslyInOrder()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 14, 45, 0, TimeSpan.Zero));

        // 1. SynchronizationContext.Current captured during StartMonitoring when stateDispatcher is null.
        using (FakeKeyboardHookBackend backend1 = new())
        {
            RecordingSyncContext syncContext = new();
            using KeyboardHook hook = new(backend1, HotkeyOption.RightCtrl, stateDispatcher: null, timeProvider: time);
            bool recording = false;
            List<string> events = [];
            hook.StartRequested += (_, _) =>
            {
                recording = true;
                events.Add("start");
            };
            hook.StopRequested += (_, _) =>
            {
                recording = false;
                events.Add("stop");
            };

            SynchronizationContext? previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(syncContext);
            try
            {
                hook.StartMonitoring(() => recording, () => recording);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            await backend1.DispatchKeyOnHookThreadAsync(
                RawLowLevelKeyEvent.HcAction,
                RawLowLevelKeyEvent.WmKeyDown,
                Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 100),
                ct);
            await backend1.DispatchKeyOnHookThreadAsync(
                RawLowLevelKeyEvent.HcAction,
                RawLowLevelKeyEvent.WmKeyUp,
                Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 400),
                ct);
            Assert.Empty(events);
            syncContext.Drain();
            Assert.Equal(["start", "stop"], events);
        }

        // 2. Null SynchronizationContext uses internal single-threaded FIFO worker.
        using (FakeKeyboardHookBackend backend2 = new())
        {
            SynchronizationContext? previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            using KeyboardHook hook = new(backend2, HotkeyOption.RightCtrl, stateDispatcher: null, timeProvider: time);
            SynchronizationContext.SetSynchronizationContext(previous);

            bool recording = false;
            TaskCompletionSource<bool> doneTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            List<string> events = [];
            hook.StartRequested += (_, _) =>
            {
                recording = true;
                events.Add("start");
            };
            hook.StopRequested += (_, _) =>
            {
                recording = false;
                events.Add("stop");
                doneTcs.TrySetResult(true);
            };

            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                hook.StartMonitoring(() => recording, () => recording);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            await backend2.DispatchKeyOnHookThreadAsync(
                RawLowLevelKeyEvent.HcAction,
                RawLowLevelKeyEvent.WmKeyDown,
                Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 100),
                ct);
            await backend2.DispatchKeyOnHookThreadAsync(
                RawLowLevelKeyEvent.HcAction,
                RawLowLevelKeyEvent.WmKeyUp,
                Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 400),
                ct);

            Assert.True(await doneTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), ct));
            Assert.Equal(["start", "stop"], events);
        }
    }

    /// <summary>Verifies initial SetWindowsHookEx failure sets Failed HookStatus, raises HookStatusChanged, and throws Win32Exception for AppState.</summary>
    [Fact]
    public void InitialInstallFailureUpdatesHookStatusAndThrowsWin32Exception()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 15, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();
        List<KeyboardHookLogEvent> logs = [];
        List<KeyboardHookStatus> statusHistory = [];

        backend.QueueInstallFailure(5); // ERROR_ACCESS_DENIED
        using KeyboardHook hook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time, logs.Add);
        hook.HookStatusChanged += (_, s) => statusHistory.Add(s);

        Win32Exception ex = Assert.Throws<Win32Exception>(() => hook.StartMonitoring(() => false, () => false));
        Assert.Equal(5, ex.NativeErrorCode);

        dispatcher.Drain();
        Assert.Equal(KeyboardHookState.Failed, hook.HookStatus.State);
        Assert.False(hook.HookStatus.IsInstalled);
        Assert.Equal(5, hook.HookStatus.LastWin32Error);
        Assert.Contains(statusHistory, s => s.State == KeyboardHookState.Failed && !s.IsInstalled && s.LastWin32Error == 5);
        Assert.Contains(logs, l => l.EventName == "hook_install_failed" && l.StatusCode == 5);
        Assert.Equal(0, backend.ActiveHookCount);
    }

    /// <summary>Verifies slow callback (&gt;= threshold) and silent OS removal (LowLevelHooksTimeout) trigger clean reinstallation, state reset, and HookStatus recovery.</summary>
    [Fact(Timeout = 5000)]
    public async Task SlowCallbackAndWatchdogReinstallHookAfterLowLevelHooksTimeout()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 15, 30, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();
        List<KeyboardHookLogEvent> logs = [];
        List<KeyboardHookStatus> statuses = [];

        bool recording = false;
        bool simulateSlow = true;
        int starts = 0;

        using KeyboardHook hook = new(
            backend,
            HotkeyOption.CtrlWin,
            dispatcher.Enqueue,
            time,
            logs.Add,
            slowCallbackThreshold: TimeSpan.FromMilliseconds(150),
            watchdogInterval: TimeSpan.FromSeconds(30));

        hook.HookStatusChanged += (_, s) => statuses.Add(s);
        hook.StartRequested += (_, _) =>
        {
            recording = true;
            starts++;
        };

        hook.StartMonitoring(
            isRecording: () =>
            {
                if (simulateSlow)
                {
                    time.Advance(TimeSpan.FromMilliseconds(200));
                }

                return recording;
            },
            isSessionActive: () => recording);

        dispatcher.Drain();
        Assert.Equal(1, backend.InstallCallCount);
        Assert.Equal(0, hook.HookStatus.ReinstallCount);

        // 1. Slow callback triggers proactive reinstall.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 100),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended, 110),
            ct);
        await backend.FlushHookThreadAsync(ct);
        dispatcher.Drain();

        Assert.Equal(1, starts);
        Assert.True(backend.InstallCallCount >= 2);
        Assert.True(hook.HookStatus.ReinstallCount >= 1);
        Assert.Equal(KeyboardHookState.Installed, hook.HookStatus.State);
        Assert.True(hook.HookStatus.IsInstalled);
        Assert.Contains(logs, l => l.EventName == "hook_slow_callback");
        Assert.Contains(logs, l => l.EventName == "hook_reinstalled");

        simulateSlow = false;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 400),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, 0x1D, RawLowLevelKeyEvent.LlkhfUp, 410),
            ct);

        // 2. Simulate OS silently dropping the hook while a modifier is held -> watchdog recovers and clears stuck modifier.
        recording = false;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 1000),
            ct);
        Assert.True(hook.AreTriggerModifiersDown);

        int countBeforeRemoval = hook.HookStatus.ReinstallCount;
        backend.SimulateSystemRemovedCurrentHook();
        await backend.TriggerWatchdogTimerOnHookThreadAsync(ct);
        dispatcher.Drain();

        Assert.Equal(countBeforeRemoval + 1, hook.HookStatus.ReinstallCount);
        Assert.Equal(KeyboardHookState.Installed, hook.HookStatus.State);
        Assert.True(hook.HookStatus.IsInstalled);
        Assert.False(hook.AreTriggerModifiersDown);
        Assert.Contains(logs, l => l.EventName == "hook_removed_detected");

        // 3. Transient reinstall failure transitions HookStatus to Failed (IsInstalled == false) then recovers on next watchdog tick.
        backend.SimulateSystemRemovedCurrentHook();
        backend.QueueInstallFailure(1450);
        await backend.TriggerWatchdogTimerOnHookThreadAsync(ct);
        dispatcher.Drain();

        Assert.Equal(KeyboardHookState.Failed, hook.HookStatus.State);
        Assert.False(hook.HookStatus.IsInstalled);
        Assert.Equal(1450, hook.HookStatus.LastWin32Error);

        await backend.TriggerWatchdogTimerOnHookThreadAsync(ct);
        dispatcher.Drain();

        Assert.Equal(KeyboardHookState.Installed, hook.HookStatus.State);
        Assert.True(hook.HookStatus.IsInstalled);
        Assert.Equal(0, hook.HookStatus.LastWin32Error);
        Assert.Equal(1, backend.ActiveHookCount);

        // Verify new hook still captures Ctrl+Win after recovery.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 2000),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended, 2010),
            ct);
        dispatcher.Drain();
        Assert.Equal(2, starts);
    }

    /// <summary>Verifies StopMonitoring, Restart, Dispose, ProcessExit, callback exception isolation, and privacy-safe logging.</summary>
    [Fact(Timeout = 5000)]
    public async Task StopDisposeProcessExitExceptionsAndLogPrivacyWorkSafely()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();
        List<KeyboardHookLogEvent> logs = [];

        KeyboardHook hook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time, logs.Add);
        hook.StartMonitoring(
            isRecording: () => throw new InvalidOperationException("Simulated state exception"),
            isSessionActive: () => false);

        // Exception inside State callback must not kill the hook thread or bubble out.
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 100),
            ct));
        Assert.False(await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftWin, 0x5B, RawLowLevelKeyEvent.LlkhfExtended, 110),
            ct));
        dispatcher.Drain();
        Assert.Contains(logs, l => l.EventName == "hook_callback_error");

        // Restarting StartMonitoring cleanly tears down the previous hook and installs a new one.
        hook.StartMonitoring(() => false, () => false);
        Assert.Equal(1, backend.ActiveHookCount);
        Assert.Equal(1, backend.ActiveTimerCount);

        // StopMonitoring uninstalls cleanly and is idempotent.
        hook.StopMonitoring();
        hook.StopMonitoring();
        dispatcher.Drain();
        Assert.Equal(0, backend.ActiveHookCount);
        Assert.Equal(0, backend.ActiveTimerCount);
        Assert.Equal(KeyboardHookState.Stopped, hook.HookStatus.State);
        Assert.False(hook.HookStatus.IsInstalled);

        // ProcessExit handler uninstalls an active hook safely.
        hook.StartMonitoring(() => false, () => false);
        Assert.Equal(1, backend.ActiveHookCount);
        hook.HandleProcessExit();
        Assert.Equal(0, backend.ActiveHookCount);
        Assert.Equal(KeyboardHookState.Stopped, hook.HookStatus.State);

        // Dispose is idempotent and prevents StartMonitoring afterwards.
        hook.Dispose();
        hook.Dispose();
        Assert.Throws<ObjectDisposedException>(() => hook.StartMonitoring(() => false, () => false));

        // Logs must never contain key codes, titles, or text.
        string serialized = JsonSerializer.Serialize(logs);
        Assert.DoesNotContain("LeftControl", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LeftWin", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("162", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("Simulated state exception", serialized, StringComparison.Ordinal);
    }

    /// <summary>Verifies constructor/StartMonitoring validation, infinite watchdog mode, hotkey sync, healthy probe stability, sleep recovery, and 10-day tick reanchor.</summary>
    [Fact(Timeout = 5000)]
    public async Task ArgumentGuardsWatchdogModesSleepRecoveryAndTickReanchorWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 17, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        RecordingDispatcher dispatcher = new();
        List<KeyboardHookLogEvent> logs = [];
        List<KeyboardHookStatus> statuses = [];

        Assert.Throws<ArgumentNullException>(() => new KeyboardHook(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHook(backend, slowCallbackThreshold: TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHook(backend, watchdogInterval: TimeSpan.Zero));

        // Infinite watchdog disables SetTimer creation.
        using (KeyboardHook noWatchdogHook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time, watchdogInterval: Timeout.InfiniteTimeSpan))
        {
            Assert.Throws<ArgumentNullException>(() => noWatchdogHook.StartMonitoring(null!, () => false));
            Assert.Throws<ArgumentNullException>(() => noWatchdogHook.StartMonitoring(() => false, null!));

            noWatchdogHook.StartMonitoring(() => false, () => false);
            Assert.Equal(0, backend.ActiveTimerCount);
            noWatchdogHook.StopMonitoring();
        }

        // Backend error == 0 fallback maps to code 1.
        backend.QueueInstallFailure(0);
        using (KeyboardHook zeroErrorHook = new(backend, HotkeyOption.CtrlWin, dispatcher.Enqueue, time))
        {
            Win32Exception ex = Assert.Throws<Win32Exception>(() => zeroErrorHook.StartMonitoring(() => false, () => false));
            Assert.Equal(1, ex.NativeErrorCode);
        }

        using KeyboardHook hook = new(
            backend,
            HotkeyOption.CtrlWin,
            dispatcher.Enqueue,
            time,
            logs.Add,
            watchdogInterval: TimeSpan.FromSeconds(30));
        hook.HookStatusChanged += (_, s) => statuses.Add(s);

        bool recording = false;
        int starts = 0;
        int stops = 0;
        hook.StartRequested += (_, _) =>
        {
            recording = true;
            starts++;
        };
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            stops++;
        };
        hook.StartMonitoring(() => recording, () => recording);
        dispatcher.Drain();
        statuses.Clear();
        logs.Clear();

        // Healthy watchdog tick inside interval does NOT bump ReinstallCount or emit HookStatusChanged.
        time.Advance(TimeSpan.FromSeconds(30));
        await backend.TriggerWatchdogTimerOnHookThreadAsync(ct);
        dispatcher.Drain();
        Assert.Equal(0, hook.HookStatus.ReinstallCount);
        Assert.Empty(statuses);

        // Sleep/stall jump (> 30s + 5s) triggers SleepOrStallRecovery reinstall.
        time.Advance(TimeSpan.FromSeconds(45));
        await backend.TriggerWatchdogTimerOnHookThreadAsync(ct);
        dispatcher.Drain();
        Assert.Equal(1, hook.HookStatus.ReinstallCount);
        Assert.Contains(logs, l => l.EventName == "hook_reinstalled");

        // Changing SelectedHotkey while running posts WmAppSyncHotkey; setting same value is a no-op.
        hook.SelectedHotkey = HotkeyOption.CtrlWin;
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.LeftControl, 0x1D, 0, 100),
            ct);
        Assert.True(hook.AreTriggerModifiersDown);
        hook.SelectedHotkey = HotkeyOption.RightAlt;
        await backend.FlushHookThreadAsync(ct);
        Assert.False(hook.AreTriggerModifiersDown);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.LeftControl, 0x1D, RawLowLevelKeyEvent.LlkhfUp, 120),
            ct);

        // Idle jump > 10 days re-anchors tick clock safely without false flutter suppression.
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmSysKeyDown,
            Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended, 200),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, starts);

        time.Advance(TimeSpan.FromDays(11));
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightMenu, 0x38, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 250),
            ct);
        dispatcher.Drain();
        Assert.Equal(1, stops);
        Assert.False(recording);
    }

    /// <summary>Verifies fallback dispatcher isolates subscriber exceptions and reentrant self-thread StopMonitoring/Dispose never deadlocks.</summary>
    [Fact(Timeout = 5000)]
    public async Task ReentrantStopAndDisposeAndFallbackSubscriberExceptionsNeverDeadlock()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 2, 18, 0, 0, TimeSpan.Zero));
        using FakeKeyboardHookBackend backend = new();
        List<KeyboardHookLogEvent> logs = [];

        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        KeyboardHook hook = new(backend, HotkeyOption.RightCtrl, stateDispatcher: null, timeProvider: time, logSink: logs.Add);
        SynchronizationContext.SetSynchronizationContext(previous);

        TaskCompletionSource disposedOnFallbackTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool recording = false;
        bool stopSelfFromHookThread = false;
        hook.StartRequested += (_, _) =>
        {
            recording = true;
            throw new InvalidOperationException("Subscriber boom");
        };
        hook.StopRequested += (_, _) =>
        {
            recording = false;
            hook.Dispose();
            disposedOnFallbackTcs.TrySetResult();
        };

        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            hook.StartMonitoring(
                isRecording: () =>
                {
                    if (stopSelfFromHookThread)
                    {
                        hook.StopMonitoring();
                    }

                    return recording;
                },
                isSessionActive: () => recording);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        // Trigger StartRequested (throws on fallback thread -> caught & logged) and StopRequested (disposes hook from fallback thread).
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 100),
            ct);
        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyUp,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended | RawLowLevelKeyEvent.LlkhfUp, 400),
            ct);

        await disposedOnFallbackTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Contains(logs, l => l.EventName == "hook_dispatch_error");

        // Reentrant StopMonitoring from inside hook thread callback must not deadlock.
        using KeyboardHook hook2 = new(backend, HotkeyOption.RightCtrl, a => a(), time);
        stopSelfFromHookThread = true;
        hook2.StartMonitoring(
            isRecording: () =>
            {
                if (stopSelfFromHookThread)
                {
                    hook2.StopMonitoring();
                }

                return false;
            },
            isSessionActive: () => false);

        await backend.DispatchKeyOnHookThreadAsync(
            RawLowLevelKeyEvent.HcAction,
            RawLowLevelKeyEvent.WmKeyDown,
            Raw(VirtualKeys.RightControl, 0x1D, RawLowLevelKeyEvent.LlkhfExtended, 200),
            ct);

        Assert.Equal(KeyboardHookState.Stopped, hook2.HookStatus.State);

        // Public constructor defaults, KeyboardHookStatus.Stopped, and invalid nCode/wParam passthrough through hook loop.
        using (KeyboardHook defaultHook = new())
        {
            Assert.Equal(HotkeyOptionExtensions.Default, defaultHook.SelectedHotkey);
            Assert.Equal(KeyboardHookStatus.Stopped, defaultHook.HookStatus);
            Assert.False(defaultHook.AreTriggerModifiersDown);
        }

        using FakeKeyboardHookBackend passthroughBackend = new();
        using KeyboardHook passthroughHook = new(passthroughBackend, HotkeyOption.CtrlWin, a => a(), time);
        passthroughHook.StartMonitoring(() => false, () => false);
        Assert.False(await passthroughBackend.DispatchKeyOnHookThreadAsync(-1, RawLowLevelKeyEvent.WmKeyDown, Raw(VirtualKeys.LeftWin), ct));
        Assert.False(await passthroughBackend.DispatchKeyOnHookThreadAsync(RawLowLevelKeyEvent.HcAction, 0x0102, Raw('A'), ct));
    }

    private sealed class RecordingDispatcher
    {
        private readonly ConcurrentQueue<Action> _actions = new();

        public void Enqueue(Action action) => _actions.Enqueue(action);

        public void Drain()
        {
            while (_actions.TryDequeue(out Action? action))
            {
                action();
            }
        }
    }

    private sealed class RecordingSyncContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _items = new();

        public override void Post(SendOrPostCallback d, object? state) => _items.Enqueue((d, state));

        public void Drain()
        {
            while (_items.TryDequeue(out var item))
            {
                item.Callback(item.State);
            }
        }
    }
}
