using System.Text;
using FsCheck.Xunit;
using Svaram.AI;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Property tests verifying Studio edit invariants, follow-up letter checks, and transform/enhance state safety.</summary>
public sealed class AppStateTransformsAndStudioPropertyTests
{
    private enum StudioEditStep : byte
    {
        InsertText,
        SetValidSelection,
        SetOutOfBoundsSelection,
        UserTypeAppend,
        FormatCurrent,
        FormatConcurrentModify,
        ClearDraft,
        CopyDraft,
        AdvanceTime,
    }

    private enum HistoryActionStep : byte
    {
        RewriteDirect,
        RewriteFormal,
        RewriteSmart,
        ToggleOriginal,
        CopyFirst,
        DeleteLast,
        QuickCompose,
        EnhanceToggle,
        AdvanceTime,
    }

    /// <summary>Verifies random Studio edit sequences never throw, maintain valid UTF-16 selections, never lose text, and produce exact undo reconstruction operations.</summary>
    [Property(MaxTest = 1000)]
    public async Task RandomStudioEditSequencesPreserveTextKeepSelectionInBoundsAndEmitExactEditOps(
        byte[] rawSteps,
        string?[]? fragments,
        int[]? offsets,
        int[]? lengths)
    {
        byte[] steps = rawSteps is { Length: > 0 } ? rawSteps : [0, 4, 6];
        if (steps.Length > 24)
        {
            steps = steps[..24];
        }

        string[] samplePool =
        [
            "Hello world.",
            "नमस्ते",
            "తెలుగు",
            "🚀 👩‍🔬",
            "e\u0301 combining",
            "   trimmed   ",
            string.Empty,
        ];
        string?[] extra = fragments ?? [];
        int[] rawOffsets = offsets ?? [];
        int[] rawLengths = lengths ?? [];

        using StateTestHarness harness = new();
        AppState state = harness.State;
        state.SelectedMode = OutputMode.Polish;

        string currentMirror = string.Empty;
        List<StudioTextEditOperation> emitted = [];
        state.StudioTextEditRequested += (_, op) =>
        {
            // Every emitted edit operation must apply cleanly to the draft immediately before this edit
            // and reconstruct the exact post-edit StudioDraft.
            Assert.InRange(op.RangeLocation, 0, currentMirror.Length);
            Assert.InRange(op.RangeLength, 0, currentMirror.Length - op.RangeLocation);
            string reconstructed = string.Concat(
                currentMirror.AsSpan(0, op.RangeLocation),
                op.ReplacementText,
                currentMirror.AsSpan(op.RangeLocation + op.RangeLength));
            Assert.Equal(state.StudioDraft, reconstructed);
            Assert.InRange(op.SelectionLocation, 0, state.StudioDraft.Length);
            Assert.InRange(op.SelectionLength, 0, state.StudioDraft.Length - op.SelectionLocation);
            emitted.Add(op);
            currentMirror = state.StudioDraft;
        };

        for (int i = 0; i < steps.Length; i++)
        {
            StudioEditStep step = (StudioEditStep)(steps[i] % 9);
            string candidate = extra.Length > 0 && extra[i % extra.Length] is { } s
                ? s
                : samplePool[i % samplePool.Length];

            switch (step)
            {
                case StudioEditStep.InsertText:
                    string beforeInsert = state.StudioDraft;
                    currentMirror = beforeInsert;
                    state.InsertIntoStudioDraft(candidate);
                    currentMirror = state.StudioDraft;
                    if (state.StudioSelection is { } insSel)
                    {
                        Assert.InRange(insSel.Location, 0, state.StudioDraft.Length);
                        Assert.InRange(insSel.Length, 0, state.StudioDraft.Length - insSel.Location);
                    }

                    break;

                case StudioEditStep.SetValidSelection:
                    int draftLen = state.StudioDraft.Length;
                    int loc = draftLen == 0 ? 0 : Math.Abs(rawOffsets.Length > 0 ? rawOffsets[i % rawOffsets.Length] : i) % (draftLen + 1);
                    int maxLen = draftLen - loc;
                    int len = maxLen == 0 ? 0 : Math.Abs(rawLengths.Length > 0 ? rawLengths[i % rawLengths.Length] : 1) % (maxLen + 1);
                    state.StudioSelection = (loc, len);
                    break;

                case StudioEditStep.SetOutOfBoundsSelection:
                    int badLoc = rawOffsets.Length > 0 ? rawOffsets[i % rawOffsets.Length] : -5;
                    int badLen = rawLengths.Length > 0 ? rawLengths[i % rawLengths.Length] : 9999;
                    state.StudioSelection = (badLoc, badLen);
                    break;

                case StudioEditStep.UserTypeAppend:
                    string nextDraft = state.StudioDraft + " " + samplePool[i % 5];
                    state.StudioDraft = nextDraft;
                    currentMirror = state.StudioDraft;
                    break;

                case StudioEditStep.FormatCurrent:
                    harness.GeminiClient.TransformHandler = (_, call, _) =>
                        Task.FromResult(string.IsNullOrWhiteSpace(call.SourceText) ? "Clean" : $"Clean: {call.SourceText.Trim()}");
                    currentMirror = state.StudioDraft;
                    await state.FormatStudioDraftAsync();
                    currentMirror = state.StudioDraft;
                    break;

                case StudioEditStep.FormatConcurrentModify:
                    TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    TaskCompletionSource<string> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    harness.GeminiClient.TransformHandler = async (_, _, token) =>
                    {
                        entered.TrySetResult();
                        return await gate.Task.WaitAsync(token);
                    };

                    if (string.IsNullOrWhiteSpace(state.StudioDraft))
                    {
                        state.StudioDraft = "seed for format";
                    }

                    currentMirror = state.StudioDraft;
                    Task pendingFormat = state.FormatStudioDraftAsync();
                    if (!pendingFormat.IsCompleted)
                    {
                        await entered.Task;
                        string userTyped = state.StudioDraft + " user-kept";
                        state.StudioDraft = userTyped;
                        currentMirror = state.StudioDraft;
                        gate.SetResult("formatted-append");
                        await pendingFormat;
                        Assert.Contains("user-kept", state.StudioDraft, StringComparison.Ordinal);
                        Assert.Contains("formatted-append", state.StudioDraft, StringComparison.Ordinal);
                    }

                    currentMirror = state.StudioDraft;
                    break;

                case StudioEditStep.ClearDraft:
                    currentMirror = state.StudioDraft;
                    state.ClearStudioDraft();
                    currentMirror = state.StudioDraft;
                    Assert.Equal(string.Empty, state.StudioDraft);
                    Assert.Null(state.StudioSelection);
                    break;

                case StudioEditStep.CopyDraft:
                    state.CopyStudioDraft();
                    break;

                case StudioEditStep.AdvanceTime:
                    harness.Time.Advance(TimeSpan.FromSeconds(2));
                    break;
            }
        }

        harness.Time.Advance(TimeSpan.FromSeconds(2));
        await state.FlushStorageAsync();
        Assert.False(state.IsQuickTransforming);
        Assert.False(state.StudioDraftCopied);
    }

    /// <summary>Property test verifying IsMeaningfulFollowUp never throws, is stable, and matches Unicode letter presence.</summary>
    [Property(MaxTest = 1000)]
    public void IsMeaningfulFollowUpPropertyNeverThrowsAndMatchesRuneLetterInvariant(string? text)
    {
        bool first = AppState.IsMeaningfulFollowUp(text!);
        bool second = AppState.IsMeaningfulFollowUp(text!);
        Assert.Equal(first, second);

        bool expected = !string.IsNullOrEmpty(text) && text.EnumerateRunes().Any(Rune.IsLetter);
        Assert.Equal(expected, first);
    }

    /// <summary>Regression test replaying exact enhance, delete, Quick Compose failure, and timer advance interleavings to ensure Error banners always settle to Resting.</summary>
    [Fact]
    public Task EnhanceDeleteAndQuickComposeFailureSequenceAlwaysSettlesToResting() =>
        RandomTransformDeleteAndQuickComposeSequencesNeverThrowAndSettleCleanly(
            [209, 109, 106, 134, 250, 19, 48, 122, 75, 41, 208, 116, 249, 251, 238, 56, 54, 48, 227, 90],
            failCompose: true);

    /// <summary>Property test verifying random transcript transform, copy, delete, Quick Compose, and Enhance sequences never throw or leak active state.</summary>
    [Property(MaxTest = 1000)]
    public async Task RandomTransformDeleteAndQuickComposeSequencesNeverThrowAndSettleCleanly(byte[] rawSteps, bool failCompose)
    {
        byte[] steps = rawSteps is { Length: > 0 } ? rawSteps : [1, 3, 4, 6];
        if (steps.Length > 20)
        {
            steps = steps[..20];
        }

        using StateTestHarness harness = new();
        AppState state = harness.State;
        state.PrependHistory(DictationRecord.Create(
            5, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "initial transcript", "Initial transcript.", 100, timeProvider: harness.Time));
        state.PrependHistory(DictationRecord.Create(
            6, OutputMode.SmartContextual, GeminiModelInfo.TranscriptionModelId, "Slack",
            "second transcript", "Second transcript.", 110, timeProvider: harness.Time));

        harness.GeminiClient.TransformHandler = (_, call, _) =>
        {
            if (failCompose)
            {
                throw new InvalidOperationException("mock failure");
            }

            return Task.FromResult($"[{call.TargetMode}] {call.SourceText}");
        };
        harness.GeminiClient.SmartTransformHandler = (_, call, _) =>
        {
            if (failCompose)
            {
                throw new InvalidOperationException("mock smart failure");
            }

            return Task.FromResult(new GeminiSmartTransformResult(
                $"Smart: {call.SourceText}", "Polished Speech", "Active App • Polished Speech", null));
        };

        List<Task> inflight = [];
        foreach (byte raw in steps)
        {
            HistoryActionStep step = (HistoryActionStep)(raw % 9);
            DictationRecord? head = state.History.Count > 0 ? state.History[0] : null;
            switch (step)
            {
                case HistoryActionStep.RewriteDirect when head is not null:
                    state.SelectOrGenerateVariant(head.Id, OutputMode.Direct);
                    break;

                case HistoryActionStep.RewriteFormal when head is not null:
                    inflight.Add(state.SelectOrGenerateVariantAsync(head.Id, OutputMode.Formal));
                    break;

                case HistoryActionStep.RewriteSmart when head is not null:
                    inflight.Add(state.SelectOrGenerateVariantAsync(head.Id, OutputMode.SmartContextual));
                    break;

                case HistoryActionStep.ToggleOriginal when head is not null:
                    state.ToggleShowOriginal(head.Id);
                    break;

                case HistoryActionStep.CopyFirst when head is not null:
                    state.CopyRecord(head);
                    break;

                case HistoryActionStep.DeleteLast when state.History.Count > 0:
                    state.DeleteHistoryRecord(state.History[^1].Id);
                    break;

                case HistoryActionStep.QuickCompose:
                    state.SelectedMode = failCompose ? OutputMode.Formal : OutputMode.Polish;
                    state.QuickComposeText = "quick text";
                    inflight.Add(state.CreateCardFromQuickTextAsync());
                    break;

                case HistoryActionStep.EnhanceToggle when head is not null:
                    state.ToggleEnhancePrompt(head.Id);
                    if (harness.AudioCapture.IsRecording)
                    {
                        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
                        state.FinishVoiceSession();
                    }

                    break;

                case HistoryActionStep.AdvanceTime:
                    harness.Time.Advance(TimeSpan.FromSeconds(4));
                    break;
            }
        }

        if (harness.AudioCapture.IsRecording)
        {
            state.CancelVoiceSession();
        }

        await Task.WhenAll(inflight);
        Assert.True(await state.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5)));

        harness.Time.Advance(TimeSpan.FromSeconds(7));
        await state.WaitForScheduledUiResetsAsync();
        await state.FlushStorageAsync();

        Assert.Null(state.TransformingRecordId);
        Assert.Empty(state.TransformingRecordIds);
        Assert.Null(state.CopiedRecordId);
        Assert.False(state.IsQuickTransforming);
        Assert.Equal(PillIndicatorState.Resting, state.PillState);
    }
}
