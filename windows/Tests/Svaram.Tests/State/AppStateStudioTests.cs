using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies Studio draft persistence, insertion, explicit undo-ready text edit operations, format, copy, clear, and dictation toggle.</summary>
public sealed class AppStateStudioTests
{
    /// <summary>Ports StudioWritingSurfaceTests.insertionRules through AppState.InsertIntoStudioDraft and verifies emitted edit operations.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StudioWritingSurfaceTests.insertionRules")]
    public async Task InsertIntoStudioDraftAppliesSelectionRulesAndEmitsExactUndoEditOperations()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        List<StudioTextEditOperation> edits = [];
        harness.State.StudioTextEditRequested += (_, op) => edits.Add(op);

        // 1. Empty draft
        harness.State.StudioDraft = string.Empty;
        harness.State.StudioSelection = null;
        harness.State.InsertIntoStudioDraft("Hello there.");
        Assert.Equal("Hello there.", harness.State.StudioDraft);
        Assert.Equal((12, 0), harness.State.StudioSelection);
        Assert.Equal(new StudioTextEditOperation(StudioTextEditKind.Insert, 0, 0, "Hello there.", 12, 0), edits[^1]);

        // 2. Append as new paragraph when selection is null
        harness.State.StudioDraft = "First note.";
        harness.State.StudioSelection = null;
        harness.State.InsertIntoStudioDraft("Second note.");
        Assert.Equal("First note.\n\nSecond note.", harness.State.StudioDraft);
        Assert.Equal((harness.State.StudioDraft.Length, 0), harness.State.StudioSelection);
        Assert.Equal(
            new StudioTextEditOperation(StudioTextEditKind.Insert, 11, 0, "\n\nSecond note.", harness.State.StudioDraft.Length, 0),
            edits[^1]);

        // 3. Insert at cursor adds space after
        harness.State.StudioDraft = "a cat";
        harness.State.StudioSelection = (2, 0);
        harness.State.InsertIntoStudioDraft("big");
        Assert.Equal("a big cat", harness.State.StudioDraft);
        Assert.Equal(new StudioTextEditOperation(StudioTextEditKind.Insert, 2, 0, "big ", 6, 0), edits[^1]);

        // 4. Replace selection
        harness.State.StudioDraft = "a cat sat";
        harness.State.StudioSelection = (2, 3);
        harness.State.InsertIntoStudioDraft("dog");
        Assert.Equal("a dog sat", harness.State.StudioDraft);
        Assert.Equal((5, 0), harness.State.StudioSelection);
        Assert.Equal(new StudioTextEditOperation(StudioTextEditKind.Insert, 2, 3, "dog", 5, 0), edits[^1]);

        // 5. Invalid out-of-bounds selection falls back to new paragraph
        harness.State.StudioDraft = "abc";
        harness.State.StudioSelection = (40, 2);
        harness.State.InsertIntoStudioDraft("x");
        Assert.Equal("abc\n\nx", harness.State.StudioDraft);
        Assert.Equal(new StudioTextEditOperation(StudioTextEditKind.Insert, 3, 0, "\n\nx", 6, 0), edits[^1]);
    }

    /// <summary>Ports StudioWritingSurfaceTests.draftPersists through AppState debounce, flush, clear, and relaunch.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StudioWritingSurfaceTests.draftPersists")]
    public async Task StudioDraftPersistsAcrossAppStateRelaunchesUntilCleared()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.Equal(string.Empty, harness.State.StudioDraft);
        harness.State.StudioDraft = "Draft that survives a relaunch";
        harness.State.FlushStudioDraft();
        await harness.State.FlushStorageAsync(ct);

        using (AppState state2 = CreateState(harness))
        {
            await state2.InitializeAsync(ct);
            Assert.Equal("Draft that survives a relaunch", state2.StudioDraft);
            state2.ClearStudioDraft();
            Assert.Equal(string.Empty, state2.StudioDraft);
            Assert.Null(state2.StudioSelection);
            await state2.FlushStudioDraftAsync(ct);
        }

        using AppState state3 = CreateState(harness);
        await state3.InitializeAsync(ct);
        Assert.Equal(string.Empty, state3.StudioDraft);
    }

    /// <summary>Ports StudioWritingSurfaceTests.formatDraft for selection replacement, whole draft format, and concurrent edit append fallback.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StudioWritingSurfaceTests.formatDraft")]
    public async Task FormatStudioDraftReplacesSelectionOrWholeDraftAndAppendsIfDraftChangedMidFlight()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        List<StudioTextEditOperation> edits = [];
        harness.State.StudioTextEditRequested += (_, op) => edits.Add(op);

        // 1. Format active selection
        harness.State.SelectedMode = OutputMode.Polish;
        harness.GeminiClient.TransformHandler = (_, _, _) => Task.FromResult("Polished sentence.");
        harness.State.StudioDraft = "keep this. um polish me";
        harness.State.StudioSelection = (11, 12);

        await harness.State.FormatStudioDraftAsync(ct);
        Assert.Equal("keep this. Polished sentence.", harness.State.StudioDraft);
        Assert.Equal((11 + "Polished sentence.".Length, 0), harness.State.StudioSelection);
        Assert.Equal(
            new StudioTextEditOperation(
                StudioTextEditKind.FormatReplace,
                11,
                12,
                "Polished sentence.",
                11 + "Polished sentence.".Length,
                0),
            edits[^1]);

        // 2. Format whole draft when selection is null or zero-length
        harness.State.StudioDraft = "um rewrite whole draft";
        harness.State.StudioSelection = (3, 0);
        harness.GeminiClient.TransformHandler = (_, _, _) => Task.FromResult("Clean whole draft.");
        await harness.State.FormatStudioDraftAsync(ct);
        Assert.Equal("Clean whole draft.", harness.State.StudioDraft);
        Assert.Equal(("Clean whole draft.".Length, 0), harness.State.StudioSelection);
        Assert.Equal(StudioTextEditKind.FormatReplace, edits[^1].Kind);

        // 3. Draft modified while formatting is in flight appends formatted result as new paragraph instead of clobbering user edit
        TaskCompletionSource formatEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> formatTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = async (_, _, token) =>
        {
            formatEntered.TrySetResult();
            return await formatTcs.Task.WaitAsync(token);
        };

        harness.State.StudioDraft = "first sentence";
        harness.State.StudioSelection = null;
        Task formatTask = harness.State.FormatStudioDraftAsync(ct);
        await formatEntered.Task.WaitAsync(ct);

        harness.State.StudioDraft = "first sentence plus user typing";
        formatTcs.SetResult("Formatted sentence.");
        await formatTask;

        Assert.Equal("first sentence plus user typing\n\nFormatted sentence.", harness.State.StudioDraft);
        Assert.Equal(StudioTextEditKind.Insert, edits[^1].Kind);
        Assert.False(harness.State.IsQuickTransforming);

        // 4. Empty or whitespace selection/draft does nothing
        int callsBefore = harness.GeminiClient.TransformCalls.Count;
        harness.State.StudioDraft = "   \n\t ";
        harness.State.StudioSelection = null;
        await harness.State.FormatStudioDraftAsync(ct);
        Assert.Equal(callsBefore, harness.GeminiClient.TransformCalls.Count);
    }

    /// <summary>Verifies CopyStudioDraft trimming and 1.6s indicator, Clear edit operation, ToggleStudioDictation, Unicode UTF-16 edits, and commands.</summary>
    [Fact(Timeout = 5000)]
    public async Task CopyClearToggleDictationUnicodeUtf16OffsetsAndCommandsWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        List<StudioTextEditOperation> edits = [];
        harness.State.StudioTextEditRequested += (_, op) => edits.Add(op);

        // Copy on blank draft is a no-op.
        harness.State.StudioDraft = "   ";
        harness.State.CopyStudioDraft();
        Assert.False(harness.State.StudioDraftCopied);
        Assert.Empty(harness.Clipboard.WrittenTexts);

        // Copy trims text, sets StudioDraftCopied for 1.6s, and restarts timer on repeat copy.
        harness.State.StudioDraft = "  नमस्ते తెలుగు 🚀  ";
        harness.State.CopyStudioDraft();
        Assert.True(harness.State.StudioDraftCopied);
        Assert.Equal("नमस्ते తెలుగు 🚀", harness.Clipboard.WrittenTexts[^1].Text);

        harness.Time.Advance(TimeSpan.FromSeconds(1.2));
        Assert.True(harness.State.StudioDraftCopied);
        await harness.State.CopyStudioDraftAsync(ct); // restarts 1.6s timer
        harness.Time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.True(harness.State.StudioDraftCopied);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.False(harness.State.StudioDraftCopied);

        // Unicode UTF-16 selection replacement in FormatStudioDraft (🚀 is 2 UTF-16 code units, 👩‍🔬 is 5 UTF-16 code units).
        string prefix = "🚀 "; // 3 UTF-16 chars
        string target = "👩‍🔬 draft e\u0301";
        string suffix = " end";
        harness.State.StudioDraft = prefix + target + suffix;
        harness.State.StudioSelection = (prefix.Length, target.Length);
        harness.State.SelectedMode = OutputMode.Polish;
        harness.GeminiClient.TransformHandler = (_, call, _) =>
        {
            Assert.Equal(target, call.SourceText);
            return Task.FromResult("Scientist draft é");
        };
        await harness.State.FormatStudioDraftAsync(ct);
        Assert.Equal("🚀 Scientist draft é end", harness.State.StudioDraft);

        // Clear emits a Clear operation reconstructing empty string, and Clear on empty emits nothing.
        int countBeforeClear = edits.Count;
        string beforeClear = harness.State.StudioDraft;
        harness.State.ClearStudioDraftCommand.Execute(null);
        Assert.Equal(countBeforeClear + 1, edits.Count);
        StudioTextEditOperation clearOp = edits[^1];
        Assert.Equal(StudioTextEditKind.Clear, clearOp.Kind);
        Assert.Equal((0, beforeClear.Length, string.Empty), (clearOp.RangeLocation, clearOp.RangeLength, clearOp.ReplacementText));
        harness.State.ClearStudioDraft();
        Assert.Equal(countBeforeClear + 1, edits.Count);

        // ToggleStudioDictation: start -> Studio target, finish -> adds to Studio draft; cancel during mic permission.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("dictated line", "Dictated line.", "Polished Speech", "Svaram Studio • Polished", null));

        await harness.State.ToggleStudioDictationAsync(ct);
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Equal(DictationTarget.Studio, harness.State.ActiveDictationTarget);
        Assert.Equal(ActiveAppContext.Studio, harness.State.ActiveContext);
        Assert.False(harness.State.ShouldShowFloatingPill);

        await harness.State.ToggleStudioDictationAsync(ct);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("Dictated line.", harness.State.StudioDraft);

        // Cancel during pending mic permission via ToggleStudioDictation.
        TaskCompletionSource<MicrophonePermissionState> permGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = token => permGate.Task.WaitAsync(token);
        Task startPending = harness.State.ToggleStudioDictationAsync(ct);
        harness.State.ToggleStudioDictation();
        await startPending;
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Relay command CanExecute checks and Format failure pill reset (3.5s).
        harness.State.QuickComposeText = "command check";
        Assert.True(harness.State.CreateCardFromQuickTextCommand.CanExecute(null));
        Assert.True(harness.State.CopyStudioDraftCommand.CanExecute(null));
        Assert.True(harness.State.FormatStudioDraftCommand.CanExecute(null));
        harness.GeminiClient.TransformHandler = (_, _, _) => throw GeminiServiceException.ApiError(503, "Busy");
        await harness.State.FormatStudioDraftAsync(ct);
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(3.5));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Dispose safety.
        harness.State.Dispose();
        harness.State.ClearStudioDraft();
        harness.State.CopyStudioDraft();
        harness.State.ToggleStudioDictation();
        harness.State.FormatStudioDraft();
        harness.State.CreateCardFromQuickText();
    }

    /// <summary>Verifies Studio caller cancellation, Quick Compose double-submit prevention, clipboard edge cases, and disposal safety.</summary>
    [Fact(Timeout = 5000)]
    public async Task StudioCancellationQuickComposeDoubleSubmitAndCopyEdgeBranchesAreHandled()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.Settings.SetHasSeededStarterHistory(true);
        await harness.State.InitializeAsync(ct);

        // Caller cancellation mid-FormatStudioDraftAsync preserves draft, appends no history, leaves Resting pill.
        harness.State.StudioDraft = "draft needs formatting";
        harness.State.StudioSelection = (0, 22);
        harness.State.SelectedMode = OutputMode.Polish;
        using CancellationTokenSource formatCancelCts = new();
        TaskCompletionSource formatStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> hungFormat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, token) =>
        {
            formatStarted.TrySetResult();
            return hungFormat.Task.WaitAsync(token);
        };

        Task formatCall = harness.State.FormatStudioDraftAsync(formatCancelCts.Token);
        await formatStarted.Task.WaitAsync(ct);
        await formatCancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => formatCall);
        Assert.False(harness.State.IsQuickTransforming);
        Assert.Equal("draft needs formatting", harness.State.StudioDraft);
        Assert.Empty(harness.State.History);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // QuickCompose double-submit guard + caller cancellation mid-flight.
        harness.State.QuickComposeText = "first quick card";
        using CancellationTokenSource quickCancelCts = new();
        TaskCompletionSource quickStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> hungQuick = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, token) =>
        {
            quickStarted.TrySetResult();
            return hungQuick.Task.WaitAsync(token);
        };

        Task firstQuick = harness.State.CreateCardFromQuickTextAsync(quickCancelCts.Token);
        await quickStarted.Task.WaitAsync(ct);
        Assert.True(harness.State.IsQuickTransforming);

        int transformCallsDuringInFlight = harness.GeminiClient.TransformCalls.Count;
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.Equal(transformCallsDuringInFlight, harness.GeminiClient.TransformCalls.Count);

        await quickCancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstQuick);
        Assert.False(harness.State.IsQuickTransforming);
        Assert.Equal("first quick card", harness.State.QuickComposeText);
        Assert.Empty(harness.State.History);

        // CopyStudioDraftAsync: whitespace-only no-op, caller cancellation, non-cancel error handling.
        harness.State.StudioDraft = "   \t  ";
        harness.State.StudioSelection = (0, 0);
        await harness.State.CopyStudioDraftAsync(ct);
        Assert.False(harness.State.StudioDraftCopied);
        Assert.Empty(harness.Clipboard.WrittenTexts);

        harness.State.StudioDraft = "Copyable studio draft";
        harness.State.StudioSelection = (0, 0);
        using CancellationTokenSource clipCancelCts = new();
        harness.Clipboard.SetTextHandler = (_, _, token) =>
        {
            clipCancelCts.Cancel();
            return Task.FromCanceled<uint>(token);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => harness.State.CopyStudioDraftAsync(clipCancelCts.Token));

        harness.Clipboard.SetTextHandler = (_, _, _) => throw new InvalidOperationException("Clipboard unavailable");
        await harness.State.CopyStudioDraftAsync(ct);
        harness.Clipboard.SetTextHandler = null;

        // Fire-and-forget FlushStudioDraft handles immediate disposal cancellation, and async methods obey Dispose.
        harness.State.StudioDraft = "flush on dispose";
        harness.State.FlushStudioDraft();
        harness.State.Dispose();
        await harness.State.FormatStudioDraftAsync(ct);
        await harness.State.CreateCardFromQuickTextAsync(ct);
        await harness.State.CopyStudioDraftAsync(ct);
        await harness.State.ToggleStudioDictationAsync(ct);
        await harness.State.FlushStudioDraftAsync(ct);
    }

    private static AppState CreateState(StateTestHarness harness) =>
        new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            harness.GeminiClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            harness.HotkeySource,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            harness.Time,
            harness.Dispatcher,
            enableSystemMonitors: false,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
}
