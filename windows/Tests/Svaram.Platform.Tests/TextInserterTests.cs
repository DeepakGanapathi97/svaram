using System.Text;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies TextInserter modifier polling, MapVirtualKey layout mapping, SendInput Ctrl+V, focus/sequence checks, and clipboard restore.</summary>
public sealed class TextInserterTests
{
    /// <summary>
    /// Ports Swift AccessibilityBridge.pasteText:
    /// waits for modifiers (high bit 0x8000 only), maps 'V' via MapVirtualKeyEx, sends Ctrl+V, verifies sequence and focus, and restores clipboard after 500ms.
    /// </summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge.pasteText")]
    public async Task PasteTextWaitsForModifiersMapsVForLayoutSendsCtrlVAndRestoresClipboardAfter500Ms()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboard clipboard = new();
        FakeForegroundWatcher foreground = new() { ForegroundTargetMatches = true, CurrentForegroundHwnd = new nint(501), CurrentForegroundThreadId = 42 };
        FakeProcessInfo processInfo = new() { CurrentProcessId = 1000 };
        FakeTextInputInterop inputInterop = new()
        {
            ForegroundHwnd = new nint(501),
            ForegroundThreadId = 42,
            KeyboardLayout = new nint(0x04090409),
            VkKeyScanResult = 0x0056,
            ControlScanCode = 0x1D,
            VScanCode = 0x34, // Dvorak physical '.' key for 'V'
        };

        // Low-order bit (0x0001 = "was pressed since last call") must NOT block; high-order bit (0x8000) MUST block until released.
        inputInterop.KeyStates[VirtualKeys.LeftWin] = 0x0001;
        inputInterop.KeyStates[VirtualKeys.RightMenu] = unchecked((short)0x8001);

        ClipboardSnapshot backup = new([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("old-clip\0"))]);
        clipboard.CurrentSnapshot = backup;

        TextInserter inserter = new(clipboard, foreground, processInfo, time, ownFieldPasteHandler: null, inputInterop);
        ActiveAppContext notepad = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);

        Task<PastePolicyDecision> pasteTask = inserter.PasteTextAsync("Hello world", notepad, restoreClipboard: true, cancellationToken: ct);

        // Modifier held -> still waiting after 30 ms (2 x 15ms).
        time.Advance(TimeSpan.FromMilliseconds(30));
        Assert.False(pasteTask.IsCompleted);
        Assert.Empty(inputInterop.SentCtrlVCalls);

        // Release Right Alt -> next poll proceeds, sends Ctrl+V, then waits 8ms settle delay.
        inputInterop.KeyStates[VirtualKeys.RightMenu] = 0x0000;
        time.Advance(TimeSpan.FromMilliseconds(15));
        time.Advance(TextInserter.PasteSettleDelay);

        PastePolicyDecision decision = await pasteTask;
        Assert.Equal(PasteOutcome.Paste, decision.Outcome);
        Assert.Single(inputInterop.SentCtrlVCalls);
        Assert.Equal((ControlScanCode: (ushort)0x1D, VVirtualKey: (ushort)0x56, VScanCode: (ushort)0x34), inputInterop.SentCtrlVCalls[0]);

        // Clipboard restore happens at 500ms only when sequence number is unchanged.
        Assert.Equal(0, clipboard.RestoreCount);
        time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Equal(0, clipboard.RestoreCount);
        time.Advance(TimeSpan.FromMilliseconds(1));
        await inserter.WaitForPendingRestoresAsync(ct);
        Assert.Equal(1, clipboard.RestoreCount);
        Assert.Equal(backup, clipboard.CurrentSnapshot);
    }

    /// <summary>Verifies non-Latin layouts (Hindi/Telugu/Russian where VkKeyScanEx returns -1) still map VK_V (0x56) through MapVirtualKeyEx.</summary>
    [Fact]
    public async Task SendPasteInputFallsBackToVkVOnNonLatinKeyboardLayoutsAndTimesOutModifiersAfter240Ms()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboard clipboard = new();
        FakeForegroundWatcher foreground = new() { ForegroundTargetMatches = true };
        FakeProcessInfo processInfo = new() { CurrentProcessId = 1000 };
        FakeTextInputInterop inputInterop = new()
        {
            ForegroundHwnd = new nint(888),
            ForegroundThreadId = 77,
            KeyboardLayout = new nint(0x04390439), // Hindi layout
            VkKeyScanResult = -1,
            ControlScanCode = 0x1D,
            VScanCode = 0x2F,
        };

        // Hold Shift past full 16 x 15ms = 240ms modifier timeout; paste still proceeds afterward (macOS parity).
        inputInterop.KeyStates[VirtualKeys.LeftShift] = unchecked((short)0x8000);
        TextInserter inserter = new(clipboard, foreground, processInfo, time, ownFieldPasteHandler: null, inputInterop);
        ActiveAppContext target = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);

        Task<bool> sendTask = inserter.SendPasteInputAsync(target, ct);
        for (int i = 0; i < ModifierReleasePolicy.MaxPollAttempts; i++)
        {
            Assert.False(sendTask.IsCompleted);
            time.Advance(ModifierReleasePolicy.PollInterval);
        }

        time.Advance(TextInserter.PasteSettleDelay);
        Assert.True(await sendTask);
        Assert.Single(inputInterop.SentCtrlVCalls);
        Assert.Equal((ushort)0x56, inputInterop.SentCtrlVCalls[0].VVirtualKey);
        Assert.Equal((ushort)0x2F, inputInterop.SentCtrlVCalls[0].VScanCode);
    }

    /// <summary>Verifies UIPI elevated targets, failed focus restore, mid-paste sequence change, mid-paste focus loss, and SendInput failure.</summary>
    [Fact]
    [Trait("Parity", "AppState+VoiceSession.deliverOutput")]
    public async Task FallsBackToCopyWhenTargetElevatedFocusLostSequenceChangedOrSendInputFails()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboard clipboard = new();
        FakeForegroundWatcher foreground = new();
        FakeProcessInfo processInfo = new() { CurrentProcessId = 1000 };
        processInfo.ElevatedPids.Add(9000);
        FakeTextInputInterop inputInterop = new() { ForegroundHwnd = new nint(700), ControlScanCode = 0x1D, VScanCode = 0x2F };

        TextInserter inserter = new(clipboard, foreground, processInfo, time, ownFieldPasteHandler: null, inputInterop);

        // 1. Elevated target -> CopyOnlyElevated without SendInput.
        ActiveAppContext adminCmd = new("Command Prompt", "cmd.exe", "Code / IDE", processIdentifier: 9000);
        PastePolicyDecision adminDecision = await inserter.PasteTextAsync("नमस्ते", adminCmd, restoreClipboard: true, cancellationToken: ct);
        Assert.Equal(PasteOutcome.CopyOnlyElevated, adminDecision.Outcome);
        Assert.Equal(SystemStrings.CopiedElevatedTarget, adminDecision.PillStatusText);
        Assert.Empty(inputInterop.SentCtrlVCalls);
        Assert.Equal("नमस्ते", clipboard.LastWrittenText);

        // 2. Focus lost and TryRestoreTargetFocusAsync fails -> CopyOnlyFocusLost without SendInput.
        ActiveAppContext notepad = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        foreground.ForegroundTargetMatches = false;
        foreground.TryRestoreResult = false;
        PastePolicyDecision focusDecision = await inserter.PasteTextAsync("తెలుగు 🚀", notepad, restoreClipboard: true, cancellationToken: ct);
        Assert.Equal(PasteOutcome.CopyOnlyFocusLost, focusDecision.Outcome);
        Assert.Equal(SystemStrings.CopiedFocusLost, focusDecision.PillStatusText);
        Assert.Equal(1, foreground.RestoreAttemptCount);
        Assert.Empty(inputInterop.SentCtrlVCalls);

        // 3. Clipboard sequence overwritten mid-paste -> SendPasteInputAsync returns false and skips restore.
        foreground.ForegroundTargetMatches = true;
        Task<bool> seqRaceTask = inserter.SendPasteInputAsync(notepad, ct);
        clipboard.SequenceNumber += 1;
        time.Advance(TextInserter.PasteSettleDelay);
        Assert.False(await seqRaceTask);

        // 4. Focus lost during 8ms settle -> SendPasteInputAsync returns false.
        Task<bool> focusRaceTask = inserter.SendPasteInputAsync(notepad, ct);
        foreground.ForegroundTargetMatches = false;
        time.Advance(TextInserter.PasteSettleDelay);
        Assert.False(await focusRaceTask);

        // 5. SendInput returns failure -> SendPasteInputAsync returns false immediately.
        foreground.ForegroundTargetMatches = true;
        inputInterop.SendInputSucceeds = false;
        Assert.False(await inserter.SendPasteInputAsync(notepad, ct));
    }

    /// <summary>Verifies PasteIntoOwnFieldAsync delegates to WinUI handler when present, or falls back to Win32 focus-gated Ctrl+V.</summary>
    [Fact]
    public async Task PasteIntoOwnFieldUsesCustomHandlerOrWin32FallbackAndSupportsCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboard clipboard = new();
        FakeForegroundWatcher foreground = new() { OwnAppFrontmost = true, OwnTextFieldFocused = true };
        FakeProcessInfo processInfo = new() { CurrentProcessId = 1000 };
        FakeTextInputInterop inputInterop = new() { ForegroundHwnd = new nint(100), ControlScanCode = 0x1D, VScanCode = 0x2F };

        string? handlerText = null;
        TextInserter customInserter = new(
            clipboard,
            foreground,
            processInfo,
            time,
            (text, token) =>
            {
                token.ThrowIfCancellationRequested();
                handlerText = text;
                return Task.FromResult(true);
            },
            inputInterop);

        Assert.True(await customInserter.PasteIntoOwnFieldAsync("e\u0301", ct));
        Assert.Equal("e\u0301", handlerText);
        Assert.Empty(inputInterop.SentCtrlVCalls);

        // Fallback without handler: requires IsOwnAppFrontmost && IsOwnTextFieldFocused.
        TextInserter fallbackInserter = new(clipboard, foreground, processInfo, time, ownFieldPasteHandler: null, inputInterop);
        Task<bool> ownTask = fallbackInserter.PasteIntoOwnFieldAsync("hello", ct);
        time.Advance(TextInserter.PasteSettleDelay);
        Assert.True(await ownTask);
        Assert.Single(inputInterop.SentCtrlVCalls);

        foreground.OwnTextFieldFocused = false;
        Assert.False(await fallbackInserter.PasteIntoOwnFieldAsync("hello", ct));

        // Cancellation mid-wait throws OperationCanceledException.
        inputInterop.KeyStates[VirtualKeys.LeftControl] = unchecked((short)0x8000);
        using CancellationTokenSource cts = new();
        Task<bool> cancelledTask = fallbackInserter.SendPasteInputAsync(
            new ActiveAppContext("Notepad", "notepad.exe", processIdentifier: 2000),
            cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);

        // Direct SendPasteInputAsync guards: elevated target, focus restore success & failure, autoPaste=false, own-app PasteIntoOwnField, and WaitForPendingRestoresAsync when idle.
        inputInterop.KeyStates[VirtualKeys.LeftControl] = 0;
        processInfo.ElevatedPids.Add(9999);
        Assert.False(await fallbackInserter.SendPasteInputAsync(new ActiveAppContext("Admin", "cmd.exe", processIdentifier: 9999), ct));

        foreground.ForegroundTargetMatches = false;
        foreground.TryRestoreResult = false;
        ActiveAppContext notepadCtx = new("Notepad", "notepad.exe", processIdentifier: 2000);
        Assert.False(await fallbackInserter.SendPasteInputAsync(notepadCtx, ct));

        foreground.TryRestoreResult = true;
        Task<bool> restoreThenPaste = fallbackInserter.SendPasteInputAsync(notepadCtx, ct);
        time.Advance(TextInserter.PasteSettleDelay);
        Assert.True(await restoreThenPaste);

        // AutoPaste=false copies without pasting.
        PastePolicyDecision copyOnlyDecision = await fallbackInserter.PasteTextAsync("copy-only", notepadCtx, restoreClipboard: true, autoPaste: false, cancellationToken: ct);
        Assert.Equal(PasteOutcome.CopyOnlyAutoPasteOff, copyOnlyDecision.Outcome);
        Assert.Equal("copy-only", clipboard.LastWrittenText);

        // Own app PasteIntoOwnField via PasteTextAsync.
        foreground.OwnAppFrontmost = true;
        foreground.OwnTextFieldFocused = true;
        ActiveAppContext ownCtx = new("Svaram", "svaram.exe", processIdentifier: 1000);
        PastePolicyDecision ownDecision = await customInserter.PasteTextAsync("own-text", ownCtx, restoreClipboard: false, autoPaste: true, selectedTab: HubTab.Preferences, cancellationToken: ct);
        Assert.Equal(PasteOutcome.PasteIntoOwnField, ownDecision.Outcome);
        Assert.Equal("own-text", handlerText);

        // Focus lost mid-WaitForRelease inside PasteIntoOwnFieldAsync returns false.
        inputInterop.KeyStates[VirtualKeys.LeftShift] = unchecked((short)0x8000);
        Task<bool> ownDropTask = fallbackInserter.PasteIntoOwnFieldAsync("hello", ct);
        foreground.OwnTextFieldFocused = false;
        inputInterop.KeyStates[VirtualKeys.LeftShift] = 0;
        time.Advance(ModifierReleasePolicy.PollInterval);
        Assert.False(await ownDropTask);

        // SendInput failure in PasteIntoOwnFieldAsync returns false.
        foreground.OwnTextFieldFocused = true;
        inputInterop.SendInputSucceeds = false;
        Assert.False(await fallbackInserter.PasteIntoOwnFieldAsync("hello", ct));

        // WaitForPendingRestoresAsync completes immediately when nothing is pending.
        await fallbackInserter.WaitForPendingRestoresAsync(ct);
    }

    private sealed class FakeClipboard : IClipboard
    {
        public uint SequenceNumber { get; set; } = 1;
        public ClipboardSnapshot? CurrentSnapshot { get; set; }
        public string? LastWrittenText { get; private set; }
        public int RestoreCount { get; private set; }

        public uint GetSequenceNumber() => SequenceNumber;

        public Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CurrentSnapshot);
        }

        public Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = excludeFromHistory;
            LastWrittenText = text;
            SequenceNumber++;
            CurrentSnapshot = new ClipboardSnapshot([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes(text + "\0"))]);
            return Task.FromResult(SequenceNumber);
        }

        public Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RestoreCount++;
            SequenceNumber++;
            CurrentSnapshot = snapshot;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeForegroundWatcher : IForegroundWatcher
    {
        public int OwnProcessId => 1000;
        public bool OwnAppFrontmost { get; set; }
        public bool OwnTextFieldFocused { get; set; }
        public bool IsOwnAppFrontmost => OwnAppFrontmost;
        public bool IsOwnTextFieldFocused => OwnTextFieldFocused;
        public ActiveAppContext LastTargetApp { get; set; } = ActiveAppContext.Empty;
        public bool ForegroundTargetMatches { get; set; } = true;
        public bool TryRestoreResult { get; set; } = true;
        public int RestoreAttemptCount { get; private set; }
        public nint CurrentForegroundHwnd { get; set; }
        public uint CurrentForegroundThreadId { get; set; }

        public event EventHandler<ActiveAppContext>? TargetAppChanged
        {
            add { }
            remove { }
        }

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public bool IsForegroundTarget(ActiveAppContext target) => ForegroundTargetMatches && target.ProcessIdentifier > 0;

        public Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default)
        {
            _ = target;
            cancellationToken.ThrowIfCancellationRequested();
            RestoreAttemptCount++;
            if (TryRestoreResult)
            {
                ForegroundTargetMatches = true;
            }

            return Task.FromResult(TryRestoreResult);
        }

        public void Dispose() { }
    }

    private sealed class FakeProcessInfo : IProcessInfo
    {
        public int CurrentProcessId { get; set; } = 1000;
        public bool IsCurrentProcessElevated { get; set; }
        public HashSet<int> ElevatedPids { get; } = [];

        public bool IsProcessElevated(int processId) => ElevatedPids.Contains(processId);
    }

    private sealed class FakeTextInputInterop : ITextInputInterop
    {
        public Dictionary<int, short> KeyStates { get; } = [];
        public nint ForegroundHwnd { get; set; }
        public uint ForegroundThreadId { get; set; }
        public nint KeyboardLayout { get; set; }
        public short VkKeyScanResult { get; set; } = 0x0056;
        public ushort ControlScanCode { get; set; } = 0x1D;
        public ushort VScanCode { get; set; } = 0x2F;
        public bool SendInputSucceeds { get; set; } = true;
        public List<(ushort ControlScanCode, ushort VVirtualKey, ushort VScanCode)> SentCtrlVCalls { get; } = [];

        public bool IsVirtualKeyDown(int virtualKey) =>
            KeyStates.TryGetValue(virtualKey, out short state) && (state & unchecked((short)0x8000)) != 0;

        public nint GetForegroundWindow() => ForegroundHwnd;

        public uint GetWindowThreadProcessId(nint hwnd) => hwnd == ForegroundHwnd ? ForegroundThreadId : 0;

        public nint GetKeyboardLayout(uint threadId) => threadId == ForegroundThreadId ? KeyboardLayout : 0;

        public short VkKeyScanEx(char ch, nint hkl)
        {
            _ = ch;
            _ = hkl;
            return VkKeyScanResult;
        }

        public uint MapVirtualKeyEx(uint code, uint mapType, nint hkl)
        {
            _ = mapType;
            _ = hkl;
            return code == VirtualKeys.Control ? ControlScanCode : VScanCode;
        }

        public uint SendCtrlV(ushort controlScanCode, ushort vVirtualKey, ushort vScanCode)
        {
            SentCtrlVCalls.Add((controlScanCode, vVirtualKey, vScanCode));
            return SendInputSucceeds ? 4u : 0u;
        }
    }
}
