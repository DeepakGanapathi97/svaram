using System.Text.Json;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies transcript variant transforms, show-original, copy, delete selection fix-up, Quick Compose, and concurrency races.</summary>
public sealed class AppStateTransformsAndHistoryTests
{
    /// <summary>Ports AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy for variants, toggle original, Quick Compose, and delete persistence.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task HistoryTransformDirectFallbackToggleOriginalQuickComposeAndZeroResurrectionDeleteMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.Equal(5, harness.State.History.Count);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        Assert.Empty(harness.State.History);
        await harness.State.FlushStorageAsync(ct);

        // Zero resurrection (BUG-08): reloading into a fresh AppState keeps history empty.
        using (AppState reloadedEmpty = CreateReloadedState(harness))
        {
            await reloadedEmpty.InitializeAsync(ct);
            Assert.Empty(reloadedEmpty.History);
        }

        DictationRecord rec = DictationRecord.Create(
            durationSeconds: 12.0,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "hey team lets ship at 4pm",
            structuredOutput: "Hey team, let's ship at 4:00 PM.",
            latencyMs: 320,
            timeProvider: harness.Time);
        harness.State.PrependHistory(rec);
        Assert.Single(harness.State.History);

        // Formal variant generation calls TransformTextAsync and copies output with 1.5s copied indicator.
        harness.GeminiClient.TransformHandler = (_, _, _) => Task.FromResult("Gemini Formal Output.");
        await harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.Formal, ct);
        Assert.False(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal(OutputMode.Formal, harness.State.History[0].ActiveMode);
        Assert.Equal("Gemini Formal Output.", harness.State.History[0].DisplayedText);
        Assert.Equal(rec.Id, harness.State.CopiedRecordId);
        Assert.Equal("Gemini Formal Output.", harness.Clipboard.WrittenTexts[^1].Text);

        harness.Time.Advance(TimeSpan.FromSeconds(1.4));
        Assert.Equal(rec.Id, harness.State.CopiedRecordId);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Null(harness.State.CopiedRecordId);

        // Clear cached formal variant and test Direct switch (synchronous, no Gemini call).
        harness.GeminiClient.TransformCalls.Clear();
        harness.State.DeleteHistoryRecord(rec.Id);
        DictationRecord rec2 = DictationRecord.Create(
            durationSeconds: 12.0,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "hey team lets ship at 4pm",
            structuredOutput: "Hey team, let's ship at 4:00 PM.",
            latencyMs: 320,
            timeProvider: harness.Time);
        harness.State.PrependHistory(rec2);

        harness.State.SelectOrGenerateVariant(rec2.Id, OutputMode.Direct);
        Assert.Equal(OutputMode.Direct, harness.State.History[0].ActiveMode);
        Assert.Equal("hey team lets ship at 4pm", harness.State.History[0].DisplayedText);
        Assert.Empty(harness.GeminiClient.TransformCalls);

        // Failed 429 formal transform keeps ActiveMode at Direct and resets error pill after 3.5s.
        harness.GeminiClient.TransformHandler = (_, _, _) =>
            throw GeminiServiceException.ApiError(429, "Rate limit");
        await harness.State.SelectOrGenerateVariantAsync(rec2.Id, OutputMode.Formal, ct);
        Assert.False(harness.State.IsTransformingRecord(rec2.Id));
        Assert.Equal(OutputMode.Direct, harness.State.History[0].ActiveMode);
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(3.4));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Retry formal transform succeeds, adds usage event, and copies formatted output.
        int usageBefore = harness.State.UsageHistory.Count;
        harness.GeminiClient.TransformHandler = (_, _, _) =>
            Task.FromResult("Dear Team,\n\nWe plan to ship at 4:00 PM.");
        await harness.State.SelectOrGenerateVariantAsync(rec2.Id, OutputMode.Formal, ct);
        Assert.False(harness.State.IsTransformingRecord(rec2.Id));
        Assert.Equal(OutputMode.Formal, harness.State.History[0].ActiveMode);
        Assert.Equal("Dear Team,\n\nWe plan to ship at 4:00 PM.", harness.State.History[0].DisplayedText);
        Assert.Equal(usageBefore + 1, harness.State.UsageHistory.Count);
        Assert.True(harness.State.UsageHistory[^1].IsPolished);

        // Show original toggles cleanly without overwriting active variant.
        harness.State.ToggleShowOriginal(rec2.Id);
        Assert.True(harness.State.History[0].IsShowingOriginal);
        Assert.Equal("hey team lets ship at 4pm", harness.State.History[0].DisplayedText);
        harness.State.ToggleShowOriginal(rec2.Id);
        Assert.False(harness.State.History[0].IsShowingOriginal);
        Assert.Equal("Dear Team,\n\nWe plan to ship at 4:00 PM.", harness.State.History[0].DisplayedText);

        // Quick Compose with Smart Contextual, star sanitization, and secure-field protection.
        harness.GeminiClient.SmartTransformHandler = (_, _, _) => Task.FromResult(new GeminiSmartTransformResult(
            TransformedText: "**Context & Goal:** Fix login timeout bug.",
            ActionTag: "Structured Prompt",
            DisplayStatus: "1Password • Structured Prompt",
            Usage: new GeminiUsageMetadata(210, 28, 238)));
        harness.State.SelectedMode = OutputMode.SmartContextual;
        harness.State.ActiveContext = new ActiveAppContext(
            appName: "1Password",
            bundleId: "1password.exe",
            category: "General",
            windowTitle: "Unlock Vault",
            selectedText: "TOP_SECRET_CREDENTIAL",
            surroundingText: "MASTER_PASSWORD",
            isSecureField: true);
        harness.State.QuickComposeText = "fix login timeout bug";
        await harness.State.CreateCardFromQuickTextAsync(ct);

        Assert.Equal(2, harness.State.History.Count);
        Assert.Equal("Context & Goal: Fix login timeout bug.", harness.State.History[0].DisplayedText);
        Assert.Equal("Structured Prompt", harness.State.History[0].ActionTag);
        Assert.Equal(210, harness.State.History[0].PromptTokens);
        Assert.Equal(28, harness.State.History[0].CandidateTokens);
        Assert.Equal(string.Empty, harness.State.QuickComposeText);
        Assert.Equal(harness.State.History[0].Id, harness.State.CopiedRecordId);
        Assert.Equal("Context & Goal: Fix login timeout bug.", harness.Clipboard.WrittenTexts[^1].Text);

        RecordedGeminiSmartTransformCall smartCall = Assert.Single(harness.GeminiClient.SmartTransformCalls);
        Assert.True(smartCall.AppContext!.IsSecureField);
        GeminiGenerateContentRequest built = GeminiRequestBuilder.BuildSmartTransformRequest(
            smartCall.SourceText,
            appContext: smartCall.AppContext);
        string sysPrompt = built.SystemInstruction!.Parts[0].Text;
        Assert.DoesNotContain("TOP_SECRET_CREDENTIAL", sysPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("MASTER_PASSWORD", sysPrompt, StringComparison.Ordinal);

        // Delete every record and verify persisted empty state across relaunch.
        foreach (DictationRecord item in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(item.Id);
        }

        Assert.Empty(harness.State.History);
        await harness.State.FlushStorageAsync(ct);

        using AppState finalReloaded = CreateReloadedState(harness);
        await finalReloaded.InitializeAsync(ct);
        Assert.Empty(finalReloaded.History);
    }

    /// <summary>Ports AppStateAndStoresTests.concurrencyGuards for variant supersede, Direct supersede, and Quick Compose double-submit guard.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.concurrencyGuards")]
    public async Task ConcurrencyGuardsSupersedeStaleTransformsAndBlockQuickComposeDoubleSubmit()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        DictationRecord rec = DictationRecord.Create(
            durationSeconds: 8.0,
            activeMode: OutputMode.Polish,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "ship release tomorrow at noon",
            structuredOutput: "Ship release tomorrow at noon.",
            latencyMs: 220,
            timeProvider: harness.Time);
        harness.State.PrependHistory(rec);

        TaskCompletionSource formalEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> formalTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource shortEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> shortTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.GeminiClient.TransformHandler = async (_, call, token) =>
        {
            if (call.TargetMode == OutputMode.Formal)
            {
                formalEntered.TrySetResult();
                return await formalTcs.Task.WaitAsync(token);
            }

            shortEntered.TrySetResult();
            return await shortTcs.Task.WaitAsync(token);
        };

        // Start Formal, then immediately start ShortForm before Formal finishes.
        Task formalTask = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.Formal, ct);
        Assert.True(harness.State.IsTransformingRecord(rec.Id));
        await formalEntered.Task.WaitAsync(ct);

        Task shortTask = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.ShortForm, ct);
        Assert.True(harness.State.IsTransformingRecord(rec.Id));
        await shortEntered.Task.WaitAsync(ct);

        // Even if the superseded Formal call throws AFTER cancellation or completes stale, it must not clear transforming or show error pill.
        formalTcs.TrySetException(GeminiServiceException.ApiError(500, "Stale formal failure"));
        await formalTask;
        Assert.True(harness.State.IsTransformingRecord(rec.Id));
        Assert.False(harness.State.PillState.IsError);

        shortTcs.SetResult("Ship tomorrow 12 PM.");
        await shortTask;
        Assert.False(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal(OutputMode.ShortForm, harness.State.History[0].ActiveMode);
        Assert.Equal("Ship tomorrow 12 PM.", harness.State.History[0].DisplayedText);
        Assert.False(harness.State.PillState.IsError);

        // Start KeyPoints slowly (ignoring token to test token guard on out-of-order late return), then switch to Direct immediately.
        TaskCompletionSource kpEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> kpTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, _) =>
        {
            kpEntered.TrySetResult();
            return kpTcs.Task;
        };

        Task kpTask = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.KeyPoints, ct);
        Assert.True(harness.State.IsTransformingRecord(rec.Id));
        await kpEntered.Task.WaitAsync(ct);

        harness.State.SelectOrGenerateVariant(rec.Id, OutputMode.Direct);
        Assert.False(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal(OutputMode.Direct, harness.State.History[0].ActiveMode);

        kpTcs.SetResult("- Bullet should not win");
        await kpTask;
        Assert.Equal(OutputMode.Direct, harness.State.History[0].ActiveMode);
        Assert.False(harness.State.History[0].Variants.ContainsKey(OutputMode.KeyPoints.ToRawValue()));

        // Quick Compose double-submit guard: two synchronous clicks execute only one transform and create one card.
        harness.GeminiClient.TransformCalls.Clear();
        TaskCompletionSource quickEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> quickTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = async (_, _, token) =>
        {
            quickEntered.TrySetResult();
            return await quickTcs.Task.WaitAsync(token);
        };

        harness.State.SelectedMode = OutputMode.Formal;
        harness.State.QuickComposeText = "quick double submit check";
        int countBefore = harness.State.History.Count;

        Task q1 = harness.State.CreateCardFromQuickTextAsync(ct);
        Task q2 = harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.True(harness.State.IsQuickTransforming);
        await quickEntered.Task.WaitAsync(ct);

        quickTcs.SetResult("Structured quick output");
        await Task.WhenAll(q1, q2);

        Assert.False(harness.State.IsQuickTransforming);
        Assert.Single(harness.GeminiClient.TransformCalls);
        Assert.Equal(countBefore + 1, harness.State.History.Count);
        Assert.Equal("Structured quick output", harness.State.History[0].DisplayedText);
    }

    /// <summary>Ports StressAndPerformanceTests.highVolumeStressBenchmark filteredHistory matching and EnhanceRewriteFindingsTests.studioIsNotATargetApp.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StressAndPerformanceTests.highVolumeStressBenchmark")]
    [Trait("Parity", "EnhanceRewriteFindingsTests.studioIsNotATargetApp")]
    public async Task FilteredHistoryAndStudioTargetContextRewriteBehaveCorrectly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        for (int i = 0; i < 200; i++)
        {
            harness.State.PrependHistory(DictationRecord.Create(
                durationSeconds: 10.0,
                activeMode: OutputMode.SmartContextual,
                modelId: GeminiModelInfo.TranscriptionModelId,
                targetAppName: i % 2 == 0 ? "Antigravity" : "Slack",
                originalTranscript: $"stress record {i}",
                structuredOutput: $"Stress Record #{i}",
                latencyMs: 250,
                timeProvider: harness.Time));
        }

        Assert.Equal(200, harness.State.History.Count);
        harness.State.HistorySearchQuery = "Slack";
        Assert.Equal(100, harness.State.FilteredHistory.Count);
        harness.State.HistorySearchQuery = "stress record 42";
        Assert.Single(harness.State.FilteredHistory);
        harness.State.HistorySearchQuery = "  ";
        Assert.Equal(200, harness.State.FilteredHistory.Count);

        // Rewriting a Studio transcript preserves ActiveAppContext.Studio (never swaps in another app name).
        DictationRecord studioRec = DictationRecord.Create(
            durationSeconds: 5.0,
            activeMode: OutputMode.Polish,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: ActiveAppContext.Studio.AppName,
            originalTranscript: "build a deployment checklist",
            structuredOutput: "Build a deployment checklist.",
            latencyMs: 180,
            targetBundleId: ActiveAppContext.Studio.BundleId,
            targetAppCategory: ActiveAppContext.Studio.Category,
            timeProvider: harness.Time);
        harness.State.PrependHistory(studioRec);
        harness.State.ActiveContext = new ActiveAppContext("Slack", "slack.exe", "Messaging / Chat");

        await harness.State.SelectOrGenerateVariantAsync(studioRec.Id, OutputMode.StructuredPrompt, ct);
        RecordedGeminiTransformCall call = Assert.Single(harness.GeminiClient.TransformCalls);
        Assert.Equal(ActiveAppContext.Studio.AppName, call.AppContext!.AppName);
        Assert.Equal(ActiveAppContext.Studio.Category, call.AppContext.Category);
    }

    /// <summary>Verifies delete during rewrite, delete selection fix-up, multi-record concurrent transforms, cache hit, Direct Quick Compose, timeouts, cancellation, Unicode, and log redaction.</summary>
    [Fact(Timeout = 5000)]
    public async Task DeleteSelectionFixupRacesCacheHitDirectQuickComposeUnicodeAndCancellationWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        foreach (DictationRecord seeded in harness.State.History.ToArray())
        {
            harness.State.DeleteHistoryRecord(seeded.Id);
        }

        DictationRecord first = DictationRecord.Create(
            5, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "नमस्ते తెలుగు 🚀 e\u0301", "नमस्ते తెలుగు 🚀 e\u0301", 100, timeProvider: harness.Time);
        DictationRecord second = DictationRecord.Create(
            6, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Slack",
            "second transcript", "Second transcript.", 100, timeProvider: harness.Time);
        harness.State.PrependHistory(first);
        harness.State.PrependHistory(second); // History = [second, first]

        // Selection fix-up: deleting selected record picks FilteredHistory[0]; deleting unselected leaves selection untouched.
        harness.State.SelectedTranscriptRecordId = second.Id;
        harness.State.PendingDeleteRecordId = second.Id;
        harness.State.DeleteHistoryRecord(second.Id);
        Assert.Equal(first.Id, harness.State.SelectedTranscriptRecordId);
        Assert.Null(harness.State.PendingDeleteRecordId);

        // Deleting an unknown ID is a safe no-op.
        harness.State.DeleteHistoryRecord(Guid.NewGuid());
        Assert.Single(harness.State.History);

        // Cache hit on existing variant makes zero Gemini calls and copies cached text.
        harness.GeminiClient.TransformCalls.Clear();
        harness.State.ToggleShowOriginal(first.Id);
        Assert.True(harness.State.History[0].IsShowingOriginal);
        harness.State.SelectOrGenerateVariant(first.Id, OutputMode.Polish);
        Assert.Empty(harness.GeminiClient.TransformCalls);
        Assert.False(harness.State.History[0].IsShowingOriginal);
        Assert.Equal("नमस्ते తెలుగు 🚀 e\u0301", harness.Clipboard.WrittenTexts[^1].Text);

        // Concurrent transforms on two separate records track TransformingRecordIds and fall back TransformingRecordId cleanly.
        DictationRecord third = DictationRecord.Create(
            7, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Cursor",
            new string('अ', 40_000), new string('अ', 40_000), 100, timeProvider: harness.Time);
        harness.State.PrependHistory(third);

        TaskCompletionSource<string> firstSlow = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> thirdSlow = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, call, token) =>
            call.SourceText.Length > 100 ? thirdSlow.Task.WaitAsync(token) : firstSlow.Task.WaitAsync(token);

        Task tFirst = harness.State.SelectOrGenerateVariantAsync(first.Id, OutputMode.Formal, ct);
        Task tThird = harness.State.SelectOrGenerateVariantAsync(third.Id, OutputMode.Formal, ct);
        Assert.True(harness.State.IsTransformingRecord(first.Id));
        Assert.True(harness.State.IsTransformingRecord(third.Id));
        Assert.Equal(third.Id, harness.State.TransformingRecordId);

        thirdSlow.SetResult("Third formal output.");
        await tThird;
        Assert.False(harness.State.IsTransformingRecord(third.Id));
        Assert.True(harness.State.IsTransformingRecord(first.Id));
        Assert.Equal(first.Id, harness.State.TransformingRecordId);

        // Delete during rewrite: deleting first while firstSlow is still pending prevents resurrection and clears TransformingRecordId.
        harness.State.DeleteHistoryRecord(first.Id);
        Assert.False(harness.State.IsTransformingRecord(first.Id));
        Assert.Null(harness.State.TransformingRecordId);
        Assert.Equal(third.Id, harness.State.SelectedTranscriptRecordId);
        firstSlow.SetResult("Should never resurrect");
        await tFirst;
        Assert.DoesNotContain(harness.State.History, r => r.Id == first.Id);

        // SmartContextual variant transform updates ActionTag.
        harness.GeminiClient.SmartTransformHandler = (_, _, _) => Task.FromResult(new GeminiSmartTransformResult(
            TransformedText: "Smart rewritten 🚀",
            ActionTag: "Executive Email",
            DisplayStatus: "Cursor • Executive Email",
            Usage: null));
        await harness.State.SelectOrGenerateVariantAsync(third.Id, OutputMode.SmartContextual, ct);
        Assert.Equal("Executive Email", harness.State.History[0].ActionTag);
        Assert.Equal("Smart rewritten 🚀", harness.State.History[0].DisplayedText);

        // Direct Quick Compose skips Gemini, records null tokens/cost, and emits no usage event.
        harness.GeminiClient.TransformCalls.Clear();
        harness.GeminiClient.SmartTransformCalls.Clear();
        int usageBeforeDirect = harness.State.UsageHistory.Count;
        harness.State.SelectedMode = OutputMode.Direct;
        harness.State.ActiveContext = new ActiveAppContext("Svaram", "svaram.exe", "General");
        harness.State.QuickComposeText = "  direct quick note  ";
        await harness.State.CreateCardFromQuickTextAsync(ct);

        Assert.Empty(harness.GeminiClient.TransformCalls);
        Assert.Empty(harness.GeminiClient.SmartTransformCalls);
        Assert.Equal(usageBeforeDirect, harness.State.UsageHistory.Count);
        Assert.Equal("Svaram Studio", harness.State.History[0].TargetAppName);
        Assert.Null(harness.State.History[0].PromptTokens);
        Assert.Null(harness.State.History[0].CandidateTokens);
        Assert.Null(harness.State.History[0].EstimatedCostUsd);

        // Caller cancellation mid-operation throws OperationCanceledException cleanly without error pill; timeout sets error pill.
        using CancellationTokenSource callerCts = new();
        TaskCompletionSource transformStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> hungTransform = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, token) =>
        {
            transformStarted.TrySetResult();
            return hungTransform.Task.WaitAsync(token);
        };

        Task cancelledCall = harness.State.SelectOrGenerateVariantAsync(third.Id, OutputMode.LongForm, callerCts.Token);
        await transformStarted.Task.WaitAsync(ct);
        await callerCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledCall);
        Assert.False(harness.State.IsTransformingRecord(third.Id));
        Assert.False(harness.State.PillState.IsError);

        // Timeout surfaces error pill and resets after 3.5s.
        harness.GeminiClient.TransformHandler = (_, _, _) =>
            throw GeminiServiceException.Timeout("Request timed out");
        harness.State.SelectedMode = OutputMode.Polish;
        harness.State.QuickComposeText = "will timeout";
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(3.5));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Blank Quick Compose text does nothing; CopyRecord copies DisplayedText.
        harness.State.QuickComposeText = "   \n  ";
        int historyCountBeforeBlank = harness.State.History.Count;
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.Equal(historyCountBeforeBlank, harness.State.History.Count);

        harness.State.CopyRecord(harness.State.History[0]);
        Assert.Equal(harness.State.History[0].Id, harness.State.CopiedRecordId);

        // Logs must never contain transcript or output text.
        string serializedLogs = JsonSerializer.Serialize(harness.Logs);
        Assert.DoesNotContain("Smart rewritten", serializedLogs, StringComparison.Ordinal);
        Assert.DoesNotContain("direct quick note", serializedLogs, StringComparison.Ordinal);
    }

    /// <summary>Verifies edge cases for variant generation, copy cancellation/error handling, record deletion during transform, and disposal safety.</summary>
    [Fact(Timeout = 5000)]
    public async Task VariantTransformsAndCopyEdgeBranchesAndDisposalAreHandled()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.Settings.SetHasSeededStarterHistory(true);
        await harness.State.InitializeAsync(ct);

        DictationRecord rec = DictationRecord.Create(
            2.0, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "hello world", "Hello world.", 50, timeProvider: harness.Time);
        harness.State.PrependHistory(rec);

        // ToggleShowOriginal / SelectOrGenerateVariantAsync on unknown IDs are safe no-ops.
        Guid missingId = Guid.NewGuid();
        harness.State.ToggleShowOriginal(missingId);
        await harness.State.SelectOrGenerateVariantAsync(missingId, OutputMode.Formal, ct);
        Assert.Single(harness.State.History);
        Assert.False(harness.State.History[0].IsShowingOriginal);

        // Sanitized-to-empty transform output preserves existing variants and does not copy empty text.
        harness.GeminiClient.TransformHandler = (_, _, _) => Task.FromResult("[SILENT]");
        await harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.Formal, ct);
        Assert.False(harness.State.IsTransformingRecord(rec.Id));
        Assert.Equal("Hello world.", harness.State.History[0].DisplayedText);
        Assert.Equal(OutputMode.Polish, harness.State.History[0].ActiveMode);
        Assert.Empty(harness.Clipboard.WrittenTexts);

        // Variant generation is ignored while an Enhance session targets the same record.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        TaskCompletionSource enhanceEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> enhanceTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.ProcessAudioHandler = async (_, _, _, token) =>
        {
            enhanceEntered.TrySetResult();
            return await enhanceTcs.Task.WaitAsync(token);
        };
        harness.State.StartEnhancingPrompt(rec.Id);
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.State.FinishVoiceSession();
        await enhanceEntered.Task.WaitAsync(ct);

        int callsBefore = harness.GeminiClient.TransformCalls.Count;
        harness.State.SelectOrGenerateVariant(rec.Id, OutputMode.KeyPoints);
        await harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.ShortForm, ct);
        Assert.Equal(callsBefore, harness.GeminiClient.TransformCalls.Count);

        // Deleting record during in-flight rewrite prevents resurrection; finish Enhance cleanly first.
        enhanceTcs.SetResult(new GeminiDictationResult("...", "...", "Direct", "Direct", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        TaskCompletionSource rewriteStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> rewriteTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, _) =>
        {
            rewriteStarted.TrySetResult();
            return rewriteTcs.Task;
        };
        Task inFlightRewrite = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.Formal, ct);
        await rewriteStarted.Task.WaitAsync(ct);
        harness.State.DeleteHistoryRecord(rec.Id);
        rewriteTcs.SetResult("Too late rewrite");
        await inFlightRewrite;
        Assert.Empty(harness.State.History);

        // CopyRecordAsync success + reset, caller cancellation, and non-cancel failure handling.
        DictationRecord rec2 = DictationRecord.Create(
            1.5, OutputMode.Polish, GeminiModelInfo.TranscriptionModelId, "Notepad",
            "copy target", "Copy target.", 40, timeProvider: harness.Time);
        harness.State.PrependHistory(rec2);

        await harness.State.CopyRecordAsync(rec2, ct);
        Assert.Equal(rec2.Id, harness.State.CopiedRecordId);
        harness.Time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.Null(harness.State.CopiedRecordId);

        using CancellationTokenSource copyCancelCts = new();
        harness.Clipboard.SetTextHandler = (_, _, token) =>
        {
            copyCancelCts.Cancel();
            return Task.FromCanceled<uint>(token);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => harness.State.CopyRecordAsync(rec2, copyCancelCts.Token));

        harness.Clipboard.SetTextHandler = (_, _, _) => throw new InvalidOperationException("Clipboard locked");
        await harness.State.CopyRecordAsync(rec2, ct);
        harness.State.CopyRecord(rec2);
        harness.Clipboard.SetTextHandler = null;

        // Post-dispose calls are safe no-ops.
        harness.State.Dispose();
        harness.State.ToggleShowOriginal(rec2.Id);
        harness.State.SelectOrGenerateVariant(rec2.Id, OutputMode.Formal);
        await harness.State.SelectOrGenerateVariantAsync(rec2.Id, OutputMode.Formal, ct);
        harness.State.CopyRecord(rec2);
        await harness.State.CopyRecordAsync(rec2, ct);
        harness.State.DeleteHistoryRecord(rec2.Id);
    }

    private static AppState CreateReloadedState(StateTestHarness harness) =>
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
