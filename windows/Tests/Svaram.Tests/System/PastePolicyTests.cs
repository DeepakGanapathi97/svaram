using System.Reflection;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies PastePolicy truth table, ClipboardRestorePolicy, ModifierReleasePolicy, copy lint, and platform interfaces.</summary>
public sealed class PastePolicyTests
{
    private const int OwnPid = 1000;
    private const int ExternalPid = 2000;

    private static readonly ActiveAppContext StudioContext = ActiveAppContext.Studio;
    private static readonly ActiveAppContext OwnAppContext = new("Svaram", "svaram.exe", "General", processIdentifier: OwnPid);
    private static readonly ActiveAppContext ExternalContext = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: ExternalPid);

    private static readonly string[] BannedCopyWords =
    [
        "Verbatim", "verbatim", "Role", "conversion structure", "specialist", "high-signal",
        "Distills", "execution-ready", "Dynamically", "warranted", "authoritative",
        "TCC", "Trust Status", "Verbatim Audio Pipeline", "Verbatim Pipeline", "Acoustic capture",
        "non-activating", "obsidian", "Click chevron", "Auto-sweep", "Single-pass", "Single-Pass",
        "Flash-Lite", "Pasted!", "& copied", "Finish & Paste", "Usage & Cost", "Shortcut & Integration",
        "Output Modes & Prompt", "Dictionaries & Vocabulary", "Words & Pace", "Show Today's Usage",
    ];

    /// <summary>Verifies the exhaustive PastePolicy truth table across DictationTarget, target context, focus, tab, auto-paste, elevation, and foreground states.</summary>
    [Fact]
    [Trait("Parity", "AppState+VoiceSession.deliverOutput")]
    public void PastePolicyTruthTableCoversAllInputCombinations()
    {
        ActiveAppContext[] targets = [StudioContext, OwnAppContext, ExternalContext];
        bool[] bools = [false, true];
        string expectedCompletedStatus = OutputMode.Polish.GetCompletedStatusText();

        foreach (DictationTarget dictationTarget in DictationTargetExtensions.AllCases)
        {
            foreach (ActiveAppContext target in targets)
            {
                foreach (bool ownFieldFocused in bools)
                {
                    foreach (HubTab tab in HubTabExtensions.AllCases)
                    {
                        foreach (bool autoPaste in bools)
                        {
                            foreach (bool elevated in bools)
                            {
                                foreach (bool fgMatches in bools)
                                {
                                    PastePolicyDecision decision = PastePolicy.Evaluate(
                                        dictationTarget: dictationTarget,
                                        targetContext: target,
                                        ownProcessId: OwnPid,
                                        ownWindowFocusedWithTextField: ownFieldFocused,
                                        selectedTab: tab,
                                        autoPaste: autoPaste,
                                        targetElevated: elevated,
                                        foregroundMatchesTarget: fgMatches,
                                        mode: OutputMode.Polish);

                                    if (dictationTarget == DictationTarget.Studio)
                                    {
                                        Assert.Equal(PasteOutcome.InsertIntoStudio, decision.Outcome);
                                        Assert.Equal("Added to Studio", decision.PillStatusText);
                                        Assert.False(decision.ShouldWriteClipboard);
                                        Assert.False(decision.ShouldSendPaste);
                                        Assert.False(decision.IsCopyOnly);
                                        continue;
                                    }

                                    bool isOwnApp = PastePolicy.IsOwnApplication(target, OwnPid);
                                    if (isOwnApp)
                                    {
                                        if (!ownFieldFocused || tab == HubTab.Transcripts)
                                        {
                                            Assert.Equal(PasteOutcome.CopyOnlyOwnApp, decision.Outcome);
                                            Assert.Equal(expectedCompletedStatus, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.False(decision.ShouldSendPaste);
                                            Assert.True(decision.IsCopyOnly);
                                        }
                                        else if (!autoPaste)
                                        {
                                            Assert.Equal(PasteOutcome.CopyOnlyAutoPasteOff, decision.Outcome);
                                            Assert.Equal(expectedCompletedStatus, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.False(decision.ShouldSendPaste);
                                            Assert.True(decision.IsCopyOnly);
                                        }
                                        else
                                        {
                                            Assert.Equal(PasteOutcome.PasteIntoOwnField, decision.Outcome);
                                            Assert.Equal(expectedCompletedStatus, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.True(decision.ShouldSendPaste);
                                            Assert.False(decision.IsCopyOnly);
                                        }
                                    }
                                    else
                                    {
                                        if (!autoPaste)
                                        {
                                            Assert.Equal(PasteOutcome.CopyOnlyAutoPasteOff, decision.Outcome);
                                            Assert.Equal(expectedCompletedStatus, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.False(decision.ShouldSendPaste);
                                            Assert.True(decision.IsCopyOnly);
                                        }
                                        else if (elevated)
                                        {
                                            Assert.Equal(PasteOutcome.CopyOnlyElevated, decision.Outcome);
                                            Assert.Equal(SystemStrings.CopiedElevatedTarget, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.False(decision.ShouldSendPaste);
                                            Assert.True(decision.IsCopyOnly);
                                        }
                                        else if (!fgMatches)
                                        {
                                            Assert.Equal(PasteOutcome.CopyOnlyFocusLost, decision.Outcome);
                                            Assert.Equal(SystemStrings.CopiedFocusLost, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.False(decision.ShouldSendPaste);
                                            Assert.True(decision.IsCopyOnly);
                                        }
                                        else
                                        {
                                            Assert.Equal(PasteOutcome.Paste, decision.Outcome);
                                            Assert.Equal(expectedCompletedStatus, decision.PillStatusText);
                                            Assert.True(decision.ShouldWriteClipboard);
                                            Assert.True(decision.ShouldSendPaste);
                                            Assert.False(decision.IsCopyOnly);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>Verifies DictationTarget captures Studio vs External at start, delivery ignores Studio tab when External, and displayStatus/Windows strings apply properly.</summary>
    [Fact]
    [Trait("Parity", "AppState.startVoiceSession")]
    public void PastePolicyCoversDictationTargetResolutionDisplayStatusAndOwnAppVariants()
    {
        // Studio insertion is decided once at recording start (own app frontmost && Studio tab), never re-read at delivery.
        Assert.Equal(DictationTarget.Studio, PastePolicy.ResolveDictationTarget(isOwnAppFrontmost: true, HubTab.Studio));
        Assert.Equal(DictationTarget.External, PastePolicy.ResolveDictationTarget(isOwnAppFrontmost: true, HubTab.Transcripts));
        Assert.Equal(DictationTarget.External, PastePolicy.ResolveDictationTarget(isOwnAppFrontmost: false, HubTab.Studio));
        Assert.Equal(DictationTarget.Studio, PastePolicy.ResolveDictationTarget(isOwnAppFrontmost: false, HubTab.Transcripts, DictationTarget.Studio));
        Assert.Equal(DictationTarget.External, PastePolicy.ResolveDictationTarget(isOwnAppFrontmost: true, HubTab.Studio, DictationTarget.External));

        // Started in Studio, user switches to Transcripts before delivery -> still InsertIntoStudio.
        PastePolicyDecision smartStudio = PastePolicy.Evaluate(
            DictationTarget.Studio,
            StudioContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: false,
            targetElevated: true,
            foregroundMatchesTarget: false,
            mode: OutputMode.SmartContextual,
            actionTag: "  Executive Email  ");
        Assert.Equal(PasteOutcome.InsertIntoStudio, smartStudio.Outcome);
        Assert.Equal("Added as Executive Email", smartStudio.PillStatusText);

        // Started in external app, user switches to Svaram Studio tab before delivery -> NOT InsertIntoStudio.
        PastePolicyDecision externalSwitchedToStudio = PastePolicy.Evaluate(
            DictationTarget.External,
            OwnAppContext,
            OwnPid,
            ownWindowFocusedWithTextField: true,
            selectedTab: HubTab.Studio,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            displayStatus: "Svaram • Prompt");
        Assert.Equal(PasteOutcome.PasteIntoOwnField, externalSwitchedToStudio.Outcome);
        Assert.Equal("Svaram • Prompt", externalSwitchedToStudio.PillStatusText);

        // macOS deliverOutput uses completedStatus (displayStatus or completedStatusText) for CopyOnlyOwnApp and CopyOnlyAutoPasteOff.
        PastePolicyDecision copyOwnCustom = PastePolicy.Evaluate(
            DictationTarget.External,
            OwnAppContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            displayStatus: "Slack • Chat Message");
        Assert.Equal(PasteOutcome.CopyOnlyOwnApp, copyOwnCustom.Outcome);
        Assert.Equal("Slack • Chat Message", copyOwnCustom.PillStatusText);

        PastePolicyDecision copyAutoPasteOffCustom = PastePolicy.Evaluate(
            DictationTarget.External,
            ExternalContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: false,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            displayStatus: "Notepad • Note");
        Assert.Equal(PasteOutcome.CopyOnlyAutoPasteOff, copyAutoPasteOffCustom.Outcome);
        Assert.Equal("Notepad • Note", copyAutoPasteOffCustom.PillStatusText);

        // Windows-only elevated and focus-lost outcomes retain their Windows status copy even when displayStatus is set.
        PastePolicyDecision elevatedDecision = PastePolicy.Evaluate(
            DictationTarget.External,
            ExternalContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: true,
            targetElevated: true,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            displayStatus: "Notepad • Note");
        Assert.Equal(PasteOutcome.CopyOnlyElevated, elevatedDecision.Outcome);
        Assert.Equal(SystemStrings.CopiedElevatedTarget, elevatedDecision.PillStatusText);

        PastePolicyDecision focusLostDecision = PastePolicy.Evaluate(
            DictationTarget.External,
            ExternalContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: false,
            mode: OutputMode.SmartContextual,
            displayStatus: "Notepad • Note");
        Assert.Equal(PasteOutcome.CopyOnlyFocusLost, focusLostDecision.Outcome);
        Assert.Equal(SystemStrings.CopiedFocusLost, focusLostDecision.PillStatusText);

        PastePolicyDecision customStatusPaste = PastePolicy.Evaluate(
            DictationTarget.External,
            ExternalContext,
            OwnPid,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Transcripts,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            displayStatus: "Notepad • Note");
        Assert.Equal(PasteOutcome.Paste, customStatusPaste.Outcome);
        Assert.Equal("Notepad • Note", customStatusPaste.PillStatusText);

        Assert.True(PastePolicy.IsOwnApplication(new ActiveAppContext("Other", "com.deepakganapathi.svaram"), OwnPid));
        Assert.True(PastePolicy.IsOwnApplication(new ActiveAppContext("Svaram", "other.exe"), 0));
        Assert.True(PastePolicy.IsOwnApplication(new ActiveAppContext("Other", "com.deepakganapathi.svaram.exe"), 0));
        Assert.True(PastePolicy.IsOwnApplication(StudioContext, 0));
        Assert.False(PastePolicy.IsOwnApplication(null, OwnPid));
        Assert.Equal(
            PasteOutcome.CopyOnlyAutoPasteOff,
            PastePolicy.Evaluate(DictationTarget.External, null, OwnPid, false, HubTab.Transcripts, false, false, false).Outcome);

        Assert.Equal("Pasting into active app", SystemStrings.FormatPastingIntoApp(null));
        Assert.Equal("Pasting into active app", SystemStrings.FormatPastingIntoApp(string.Empty));
        Assert.Equal("Pasting into Notepad", SystemStrings.FormatPastingIntoApp("Notepad"));
    }

    /// <summary>Verifies every user-facing string in SystemStrings passes PlainLanguageCopyTests and consumerCopyLint rules.</summary>
    [Fact]
    public void SystemStringsPassPlainLanguageAndConsumerCopyLint()
    {
        FieldInfo[] stringConstants = typeof(SystemStrings)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.FieldType == typeof(string))
            .ToArray();

        Assert.NotEmpty(stringConstants);

        foreach (FieldInfo field in stringConstants)
        {
            string value = (string)field.GetValue(null)!;
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty string constant {field.Name}.");
            Assert.DoesNotContain("&", value, StringComparison.Ordinal);
            Assert.False(value.EndsWith('!'), $"{field.Name} ends with '!': {value}");
            Assert.False(value.EndsWith("...", StringComparison.Ordinal), $"{field.Name} ends with '...': {value}");

            foreach (string banned in BannedCopyWords)
            {
                Assert.DoesNotContain(banned, value, StringComparison.Ordinal);
            }

            foreach (Rune rune in value.EnumerateRunes())
            {
                Assert.False(rune.Value is >= 0x1F300 and <= 0x1FAFF, $"{field.Name} contains emoji: {value}");
            }
        }
    }

    /// <summary>
    /// Ports Swift AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip (portable snapshot + restore policy):
    /// preserves multi-format items and restores after 500ms only when enabled and sequence number is unchanged.
    /// </summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip")]
    public async Task ClipboardRestorePolicyPreservesMultiFormatSnapshotAndChecks500MsSequenceNumber()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero));
        FakeClipboard clipboard = new();

        ClipboardSnapshot originalSnapshot = new(
        [
            new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("rich text backup\0")),
            new ClipboardFormatData(49999, "com.svaram.test.custom", new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }),
        ]);
        ClipboardSnapshot equalDistinctSnapshot = new(
        [
            new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("rich text backup\0")),
            new ClipboardFormatData(49999, "com.svaram.test.custom", new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }),
        ]);
        ClipboardSnapshot differentSnapshot = new(
        [
            new ClipboardFormatData(14, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("rich text backup\0")),
            new ClipboardFormatData(49999, "com.svaram.test.other", new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }),
        ]);
        ClipboardSnapshot differentBytesSnapshot = new(
        [
            new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("rich text backup\0")),
            new ClipboardFormatData(49999, "com.svaram.test.custom", new byte[] { 0x01, 0x02 }),
        ]);
        Assert.Equal(originalSnapshot, equalDistinctSnapshot);
        Assert.Equal(originalSnapshot.GetHashCode(), equalDistinctSnapshot.GetHashCode());
        Assert.NotEqual(originalSnapshot, differentSnapshot);
        Assert.NotEqual(originalSnapshot, differentBytesSnapshot);
        Assert.False(originalSnapshot.Equals(null));
        Assert.False(originalSnapshot.Entries[0].Equals((ClipboardFormatData?)null));
        Assert.NotEqual(originalSnapshot.Entries[0], new ClipboardFormatData(13, "OTHER", originalSnapshot.Entries[0].Data));

        clipboard.CurrentSnapshot = originalSnapshot;
        clipboard.SequenceNumber = 10;

        ClipboardSnapshot? captured = await clipboard.CaptureSnapshotAsync(ct);
        Assert.NotNull(captured);
        Assert.False(captured.IsEmpty);

        uint writtenSeq = await clipboard.SetTextAsync("temporary dictated paste", excludeFromHistory: true, ct);
        Assert.Equal(11u, writtenSeq);

        // Before 500ms, restore has not happened yet.
        Task<bool> restoreTask = ClipboardRestorePolicy.RestoreIfUnchangedAsync(
            clipboard,
            captured,
            writtenSeq,
            restoreClipboardSetting: true,
            timeProvider: time,
            cancellationToken: ct);

        time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.False(restoreTask.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(1));

        bool restored = await restoreTask;
        Assert.True(restored);
        Assert.Equal(originalSnapshot, clipboard.CurrentSnapshot);

        // If user or another process changes clipboard before 500ms, sequence number differs -> must NOT restore.
        uint writtenSeq2 = await clipboard.SetTextAsync("dictation 2", excludeFromHistory: true, ct);
        Task<bool> blockedRestoreTask = ClipboardRestorePolicy.RestoreIfUnchangedAsync(
            clipboard,
            captured,
            writtenSeq2,
            restoreClipboardSetting: true,
            timeProvider: time,
            cancellationToken: ct);
        clipboard.SequenceNumber++; // Simulate external Ctrl+C during the 500ms window.
        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.False(await blockedRestoreTask);

        // Setting off, null, or empty snapshot skips restore immediately (even with null TimeProvider).
        Assert.False(await ClipboardRestorePolicy.RestoreIfUnchangedAsync(clipboard, null, clipboard.SequenceNumber, true, null, ct));
        Assert.False(await ClipboardRestorePolicy.RestoreIfUnchangedAsync(clipboard, captured, clipboard.SequenceNumber, false, time, ct));
        Assert.False(await ClipboardRestorePolicy.RestoreIfUnchangedAsync(clipboard, new ClipboardSnapshot([]), clipboard.SequenceNumber, true, time, ct));

        // Cancellation mid-wait throws OperationCanceledException without restoring.
        using CancellationTokenSource cts = new();
        Task<bool> cancelledTask = ClipboardRestorePolicy.RestoreIfUnchangedAsync(
            clipboard,
            captured,
            clipboard.SequenceNumber,
            restoreClipboardSetting: true,
            timeProvider: time,
            cancellationToken: cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);
    }

    /// <summary>Verifies ModifierReleasePolicy polls up to 16 x 15 ms via TimeProvider before timing out or succeeding.</summary>
    [Fact]
    public async Task ModifierReleasePolicyPollsUpTo16Times15MsAndSupportsCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.Zero));

        // Already released -> immediate true without advancing clock (and works with default System TimeProvider).
        DateTimeOffset start = time.GetUtcNow();
        bool immediate = await ModifierReleasePolicy.WaitForReleaseAsync(() => false, time, ct);
        Assert.True(immediate);
        Assert.True(await ModifierReleasePolicy.WaitForReleaseAsync(() => false, null, ct));
        Assert.Equal(start, time.GetUtcNow());

        // Releases on 4th poll (after 3 x 15 ms = 45 ms).
        int checks = 0;
        Task<bool> delayedTask = ModifierReleasePolicy.WaitForReleaseAsync(() => ++checks < 4, time, ct);
        for (int i = 0; i < 3; i++)
        {
            Assert.False(delayedTask.IsCompleted);
            time.Advance(TimeSpan.FromMilliseconds(15));
        }

        Assert.True(await delayedTask);

        // Never releases -> times out after 16 x 15 ms = 240 ms and returns false.
        Task<bool> timeoutTask = ModifierReleasePolicy.WaitForReleaseAsync(() => true, time, ct);
        for (int i = 0; i < 16; i++)
        {
            Assert.False(timeoutTask.IsCompleted);
            time.Advance(TimeSpan.FromMilliseconds(15));
        }

        Assert.False(await timeoutTask);

        // Cancellation throws cleanly.
        using CancellationTokenSource cts = new();
        Task<bool> cancelledTask = ModifierReleasePolicy.WaitForReleaseAsync(() => true, time, cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);
    }

    private sealed class FakeClipboard : IClipboard
    {
        public uint SequenceNumber { get; set; }

        public ClipboardSnapshot? CurrentSnapshot { get; set; }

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
            SequenceNumber++;
            CurrentSnapshot = new ClipboardSnapshot([
                new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes(text + "\0")),
            ]);
            return Task.FromResult(SequenceNumber);
        }

        public Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SequenceNumber++;
            CurrentSnapshot = snapshot;
            return Task.FromResult(true);
        }
    }
}
