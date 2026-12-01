using System.Text.Json;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies Enhance prompt recording, meaningful follow-up guard, re-styling, accumulation, and Enhance/rewrite/delete races.</summary>
public sealed class AppStateEnhanceTests
{
    /// <summary>Ports EnhanceRewriteFindingsTests.noiseFollowUpIsIgnored plus Unicode and empty inputs.</summary>
    [Fact]
    [Trait("Parity", "EnhanceRewriteFindingsTests.noiseFollowUpIsIgnored")]
    public void IsMeaningfulFollowUpRejectsNoiseDigitsSymbolsAndAcceptsWordsAcrossScripts()
    {
        Assert.False(AppState.IsMeaningfulFollowUp("3"));
        Assert.False(AppState.IsMeaningfulFollowUp("  . "));
        Assert.True(AppState.IsMeaningfulFollowUp("shorter"));
        Assert.True(AppState.IsMeaningfulFollowUp("make it 3 bullets"));

        Assert.False(AppState.IsMeaningfulFollowUp(string.Empty));
        Assert.False(AppState.IsMeaningfulFollowUp(null!));
        Assert.False(AppState.IsMeaningfulFollowUp("🚀 123 !?"));
        Assert.True(AppState.IsMeaningfulFollowUp("छोटा करो"));
        Assert.True(AppState.IsMeaningfulFollowUp("చిన్నది చేయి"));
        Assert.True(AppState.IsMeaningfulFollowUp("e\u0301"));
    }

    /// <summary>Verifies full Enhance pipeline across SmartContextual, named mode, and Direct mode with context fallback and accumulation.</summary>
    [Fact(Timeout = 5000)]
    public async Task EnhanceSessionTranscriptionsRestylesAccumulatesMetricsCopiesAndResetsPill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        // 1. Named mode (Formal) with preserved context.
        DictationRecord formalRec = DictationRecord.Create(
            durationSeconds: 4.0,
            activeMode: OutputMode.Formal,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Outlook",
            originalTranscript: "tell priya launch moves to friday",
            structuredOutput: "Hi Priya, the launch moves to Friday.",
            latencyMs: 250,
            actionTag: "Formal",
            targetBundleId: "outlook.exe",
            targetAppCategory: "Email",
            promptTokens: 100,
            candidateTokens: 20,
            estimatedCostUsd: 0.0001,
            timeProvider: harness.Time);
        harness.State.PrependHistory(formalRec);
        harness.State.ActiveContext = new ActiveAppContext("Slack", "slack.exe", "Messaging / Chat");

        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture(seconds: 2.0);
        harness.ComposeClient.ProcessAudioHandler = (_, call, _, _) =>
        {
            Assert.Equal(OutputMode.Direct, call.Mode);
            Assert.True(call.SkipPolishing);
            Assert.Equal("Windows", call.AppContext!.AppName);
            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: "  also copy arjun  ",
                StructuredOutput: "also copy arjun",
                ActionTag: "Direct Transcript",
                DisplayStatus: "Transcript pasted",
                Usage: new GeminiUsageMetadata(184, 5, 189),
                PromptVersion: "2026-11-30.1"));
        };
        harness.ComposeClient.TransformHandler = (_, call, _) =>
        {
            Assert.Equal(OutputMode.Formal, call.TargetMode);
            Assert.Equal("Outlook", call.AppContext!.AppName);
            Assert.Equal("tell priya launch moves to friday\n\n[Additional Context]: also copy arjun", call.SourceText);
            return Task.FromResult("Hi Priya and Arjun, the launch moves to Friday.");
        };

        int usageBefore = harness.State.UsageHistory.Count;
        harness.State.ToggleEnhancePrompt(formalRec.Id);
        Assert.Equal(formalRec.Id, harness.State.EnhancingRecordId);
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.False(harness.State.IsTransformingRecord(formalRec.Id));

        harness.State.ToggleEnhancePrompt(formalRec.Id);
        Assert.Null(harness.State.EnhancingRecordId);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        DictationRecord updated = harness.State.History[0];
        Assert.Equal("tell priya launch moves to friday\n\n[Additional Context]: also copy arjun", updated.OriginalTranscript);
        Assert.Equal("Hi Priya and Arjun, the launch moves to Friday.", updated.DisplayedText);
        Assert.Equal(6.0, updated.DurationSeconds, 3);
        Assert.False(updated.IsShowingOriginal);
        Assert.True(updated.PromptTokens > 100);
        Assert.True(updated.CandidateTokens > 20);
        Assert.True(updated.EstimatedCostUsd > 0.0001);
        Assert.Equal(formalRec.Id, harness.State.CopiedRecordId);
        Assert.Equal("Hi Priya and Arjun, the launch moves to Friday.", harness.Clipboard.WrittenTexts[^1].Text);
        Assert.Equal(usageBefore + 1, harness.State.UsageHistory.Count);
        Assert.Equal(3, harness.State.UsageHistory[^1].WordCount); // wordCount of "also copy arjun"
        Assert.True(harness.State.UsageHistory[^1].IsPolished);

        Assert.Equal(PillIndicatorState.Completed("Prompt enhanced and copied"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(1.7));
        Assert.Equal(PillIndicatorState.Completed("Prompt enhanced and copied"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 2. SmartContextual record with Empty preserved context falls back to current session context and updates ActionTag.
        DictationRecord emptyCtxSmart = DictationRecord.Create(
            durationSeconds: 3.0,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: string.Empty,
            originalTranscript: "review the api pr",
            structuredOutput: "Review the API PR.",
            latencyMs: 200,
            timeProvider: harness.Time);
        harness.State.PrependHistory(emptyCtxSmart);
        harness.ContextReader.BaselineResult = new ActiveAppContext("Cursor", "cursor.exe", "Code / IDE");
        harness.ContextReader.EnrichedResult = new ActiveAppContext("Cursor", "cursor.exe", "Code / IDE", windowTitle: "PR #42");

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new ComposeDictationResult("make it three bullets", "make it three bullets", "Direct", "Direct", null, null));
        harness.ComposeClient.SmartTransformHandler = (_, call, _) =>
        {
            Assert.Equal("Cursor", call.AppContext!.AppName);
            return Task.FromResult(new ComposeSmartTransformResult(
                TransformedText: "- Check auth\n- Check latency\n- Check tests",
                ActionTag: "Code Review",
                DisplayStatus: "Cursor • Code Review",
                Usage: new GeminiUsageMetadata(300, 30, 340, thoughtsTokenCount: 10),
                PromptVersion: "2026-11-30.1"));
        };

        harness.State.StartEnhancingPrompt(emptyCtxSmart.Id);
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal("Code Review", harness.State.History[0].ActionTag);
        Assert.Equal("- Check auth\n- Check latency\n- Check tests", harness.State.History[0].DisplayedText);

        // 3. Direct mode record skips SmartTransform/Transform calls and sets ModelRewriter = null.
        DictationRecord directRec = DictationRecord.Create(
            durationSeconds: 2.0,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Notepad",
            originalTranscript: "first line",
            structuredOutput: "first line",
            latencyMs: 120,
            timeProvider: harness.Time);
        harness.State.PrependHistory(directRec);
        int transformCountBeforeDirect = harness.ComposeClient.TransformCalls.Count;
        int smartCountBeforeDirect = harness.ComposeClient.SmartTransformCalls.Count;

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new ComposeDictationResult("नमस्ते 🚀", "नमस्ते 🚀", "Direct", "Direct", null, null));
        harness.State.ToggleEnhancePrompt(directRec.Id);
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(transformCountBeforeDirect, harness.ComposeClient.TransformCalls.Count);
        Assert.Equal(smartCountBeforeDirect, harness.ComposeClient.SmartTransformCalls.Count);
        Assert.Equal("first line\n\n[Additional Context]: नमस्ते 🚀", harness.State.History[0].DisplayedText);
        Assert.False(harness.State.UsageHistory[^1].IsPolished);
        Assert.Null(harness.State.UsageHistory[^1].ModelRewriter);

        // Logs never contain transcript or additional context text.
        string serializedLogs = JsonSerializer.Serialize(harness.Logs);
        Assert.DoesNotContain("also copy arjun", serializedLogs, StringComparison.Ordinal);
        Assert.DoesNotContain("[Additional Context]", serializedLogs, StringComparison.Ordinal);
    }

    /// <summary>Verifies non-meaningful follow-up aborts cleanly, toggle switches target records, unknown record is ignored, and Enhance failure does not set retry.</summary>
    [Fact(Timeout = 5000)]
    public async Task NoiseFollowUpToggleSwitchUnknownRecordAndEnhanceFailureBehaveCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        // Unknown record ID does nothing.
        harness.State.StartEnhancingPrompt(Guid.NewGuid());
        Assert.Null(harness.State.EnhancingRecordId);
        Assert.False(harness.AudioCapture.IsRecording);

        DictationRecord recA = DictationRecord.Create(
            3, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "original A", "Original A.", 100, timeProvider: harness.Time);
        DictationRecord recB = DictationRecord.Create(
            3, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "original B", "Original B.", 100, timeProvider: harness.Time);
        harness.State.PrependHistory(recA);
        harness.State.PrependHistory(recB);

        // Toggling Enhance for recB while recA is recording cancels recA session (1 abort cue) and starts recording for recB.
        harness.State.ToggleEnhancePrompt(recA.Id);
        Assert.Equal(recA.Id, harness.State.EnhancingRecordId);
        harness.State.ToggleEnhancePrompt(recB.Id);
        Assert.Equal(recB.Id, harness.State.EnhancingRecordId);
        Assert.Equal(1, harness.AudioCapture.CancelCount);
        Assert.Equal(1, harness.SoundCues.AbortCount);

        // Noise-only follow-up ("3") plays a second abort cue, resets pill to Resting, and leaves recB unchanged.
        int usageBefore = harness.State.UsageHistory.Count;
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture(seconds: 1.5);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new ComposeDictationResult("3", "3", "Direct", "Direct", null, null));
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(2, harness.SoundCues.AbortCount);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal("original B", harness.State.History[0].OriginalTranscript);
        Assert.Equal(usageBefore, harness.State.UsageHistory.Count);

        // Toggle while awaiting mic permission cancels permission flow cleanly.
        TaskCompletionSource<MicrophonePermissionState> permTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = token => permTcs.Task.WaitAsync(token);
        harness.State.ToggleEnhancePrompt(recB.Id);
        Assert.Equal(recB.Id, harness.State.EnhancingRecordId);
        harness.State.ToggleEnhancePrompt(recB.Id);
        Assert.Null(harness.State.EnhancingRecordId);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Compose error during Enhance surfaces error pill for 3.0s and never populates CanRetryLastDictation.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.RequestPermissionHandler = null;
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
            throw ComposeServiceException.ApiError(503, "Service overloaded");

        harness.State.ToggleEnhancePrompt(recB.Id);
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.False(harness.State.CanRetryLastDictation);
        Assert.False(harness.State.IsTransformingRecord(recB.Id));
        Assert.Equal(PillIndicatorState.Error("Service error (503): Service overloaded"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
    }

    /// <summary>Verifies Enhance during an in-flight rewrite cancels the stale rewrite, delete during Enhance avoids resurrection, and cancel during Enhance cleans up.</summary>
    [Fact(Timeout = 5000)]
    public async Task EnhanceDuringRewriteAndDeleteOrCancelDuringEnhancePreserveStateInvariants()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        DictationRecord rec = DictationRecord.Create(
            4.0, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Slack",
            "initial note", "Initial note.", 150, timeProvider: harness.Time);
        harness.State.PrependHistory(rec);

        // 1. Enhance during rewrite: stale rewrite (even if it ignores CancellationToken and finishes later) must NOT clear transforming early or overwrite enhanced output.
        TaskCompletionSource rewriteEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> staleRewriteTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource enhanceSttEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ComposeDictationResult> enhanceSttTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.ComposeClient.TransformHandler = (_, call, token) =>
        {
            if (call.TargetMode == OutputMode.Formal)
            {
                rewriteEntered.TrySetResult();
                return staleRewriteTcs.Task; // deliberately uncooperative to prove token guard also protects Enhance
            }

            return Task.FromResult("Enhanced polish output.");
        };
        harness.ComposeClient.ProcessAudioHandler = async (_, _, _, token) =>
        {
            enhanceSttEntered.TrySetResult();
            return await enhanceSttTcs.Task.WaitAsync(token);
        };

        Task rewriteTask = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.Formal, ct);
        await rewriteEntered.Task.WaitAsync(ct);
        Assert.True(harness.State.IsTransformingRecord(rec.Id));

        harness.State.ToggleEnhancePrompt(rec.Id);
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture(seconds: 2.0);
        harness.State.FinishVoiceSession();
        await enhanceSttEntered.Task.WaitAsync(ct);
        Assert.True(harness.State.IsTransformingRecord(rec.Id));

        // Stale rewrite resolves while Enhance STT is still in flight -> must NOT clear IsTransformingRecord or set Formal or copy!
        staleRewriteTcs.SetResult("Stale pre-enhance formal output");
        await rewriteTask;
        Assert.True(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal(OutputMode.Polish, harness.State.History[0].ActiveMode);
        Assert.Empty(harness.Clipboard.WrittenTexts);

        // Now Enhance completes -> Polish enhanced output wins!
        enhanceSttTcs.SetResult(new ComposeDictationResult("add owner priya", "add owner priya", "Direct", "Direct", null, null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.False(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal(OutputMode.Polish, harness.State.History[0].ActiveMode);
        Assert.Equal("Enhanced polish output.", harness.State.History[0].DisplayedText);
        Assert.Equal("Enhanced polish output.", harness.Clipboard.WrittenTexts[^1].Text);

        // 2. Delete during Enhance processing never resurrects the record or copies anything.
        TaskCompletionSource deleteSttEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ComposeDictationResult> deleteSttTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.ProcessAudioHandler = async (_, _, _, token) =>
        {
            deleteSttEntered.TrySetResult();
            return await deleteSttTcs.Task.WaitAsync(token);
        };
        int clipCountBeforeDeleteRace = harness.Clipboard.WrittenTexts.Count;
        harness.State.StartEnhancingPrompt(rec.Id);
        harness.State.FinishVoiceSession();
        await deleteSttEntered.Task.WaitAsync(ct);

        harness.State.DeleteHistoryRecord(rec.Id);
        Assert.Empty(harness.State.History);
        Assert.False(harness.State.IsTransformingRecord(rec.Id));

        deleteSttTcs.SetResult(new ComposeDictationResult("too late", "too late", "Direct", "Direct", null, null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Empty(harness.State.History);
        Assert.Equal(clipCountBeforeDeleteRace, harness.Clipboard.WrittenTexts.Count);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 3. Cancel via pill close button mid-Enhance leaves record unchanged and clears transforming state.
        DictationRecord rec2 = DictationRecord.Create(
            3.0, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "keep intact", "Keep intact.", 100, timeProvider: harness.Time);
        harness.State.PrependHistory(rec2);

        TaskCompletionSource cancelSttEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ComposeDictationResult> cancelSttTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.ProcessAudioHandler = async (_, _, _, token) =>
        {
            cancelSttEntered.TrySetResult();
            return await cancelSttTcs.Task.WaitAsync(token);
        };

        harness.State.StartEnhancingPrompt(rec2.Id);
        harness.State.FinishVoiceSession();
        await cancelSttEntered.Task.WaitAsync(ct);
        Assert.True(harness.State.IsTransformingRecord(rec2.Id));

        harness.State.CancelVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.False(harness.State.IsTransformingRecord(rec2.Id));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal("keep intact", harness.State.History[0].OriginalTranscript);
    }

    /// <summary>Verifies Enhance status callbacks, post-STT record deletion, context fallback, non-meaningful follow-up abort, and disposal safety.</summary>
    [Fact(Timeout = 5000)]
    public async Task EnhanceStatusUpdatesPostSttDeletePreservedFallbackAndDisposeBranchesAreHandled()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.Settings.SetHasSeededStarterHistory(true);
        await harness.State.InitializeAsync(ct);
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;

        // 1. Empty preserved context falls back to session context; onStatusUpdate updates PillState;
        //    deleting the target AFTER ProcessAudioAsync completes skips update safely.
        DictationRecord target = DictationRecord.Create(
            2.0, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "",
            "initial note", "Initial note.", 80,
            targetBundleId: "", windowTitle: "", documentName: "",
            timeProvider: harness.Time);
        harness.State.PrependHistory(target);

        TaskCompletionSource transformEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> transformTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.ProcessAudioHandler = (_, _, onStatus, _) =>
        {
            onStatus?.Invoke("Transcribing speech");
            Assert.True(harness.State.PillState.IsProcessing);
            Assert.Equal("Transcribing speech", harness.State.PillState.Message);
            return Task.FromResult(new ComposeDictationResult(
                "add deadline friday", "add deadline friday", "Direct", "Direct", null, null));
        };
        harness.ComposeClient.TransformHandler = (_, _, _) =>
        {
            transformEntered.TrySetResult();
            return transformTcs.Task;
        };

        harness.State.StartEnhancingPrompt(target.Id);
        // Second StartEnhancingPrompt while already recording is ignored.
        harness.State.StartEnhancingPrompt(target.Id);
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.State.FinishVoiceSession();

        await transformEntered.Task.WaitAsync(ct);
        harness.State.DeleteHistoryRecord(target.Id);
        transformTcs.SetResult("Updated after delete");
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Empty(harness.State.History);
        Assert.Empty(harness.Clipboard.WrittenTexts);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 2. Non-meaningful punctuation follow-up aborts without touching record.
        DictationRecord fallbackRec = DictationRecord.Create(
            2.0, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "",
            "draft", "Draft.", 60,
            targetBundleId: "", windowTitle: "", documentName: "",
            timeProvider: harness.Time);
        harness.State.PrependHistory(fallbackRec);

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new ComposeDictationResult("...", "...", "Direct", "Direct", null, null));
        harness.State.ToggleEnhancePrompt(fallbackRec.Id);
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("draft", harness.State.History[0].OriginalTranscript);
        Assert.Contains(harness.Logs, entry => entry.EventName == "enhance_no_meaningful_speech");

        // Post-dispose safety on Enhance commands.
        harness.State.Dispose();
        harness.State.ToggleEnhancePrompt(fallbackRec.Id);
        harness.State.StartEnhancingPrompt(fallbackRec.Id);
    }
}
