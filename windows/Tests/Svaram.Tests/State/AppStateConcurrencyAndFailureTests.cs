using System.Text;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Svaram.Tests.Audio;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies AppState concurrency ordering, newest-owns-pill, failure matrix, paste policy outcomes, and Unicode/max edge cases.</summary>
public sealed class AppStateConcurrencyAndFailureTests
{
    /// <summary>Verifies two back-to-back dictations paste in spoken order even on out-of-order compose completion, and only the newest updates the pill.</summary>
    [Fact(Timeout = 5000)]
    public async Task BackToBackDictationsDeliverInSpokenOrderAndOnlyNewestOwnsPill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        TaskCompletionSource run1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Returned = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run1Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run2Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> pastedOrder = [];

        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            string latestText = harness.Clipboard.WrittenTexts[^1].Text;
            pastedOrder.Add(latestText);
            return Task.FromResult(true);
        };

        harness.GeminiClient.ProcessAudioHandler = async (_, call, onStatus, token) =>
        {
            if (call.AudioDurationSeconds < 2.5)
            {
                run1Entered.TrySetResult();
                GeminiDictationResult res1 = await run1Tcs.Task.WaitAsync(token);
                onStatus?.Invoke("Notepad • Stale Tag 1");
                return res1;
            }

            run2Entered.TrySetResult();
            onStatus?.Invoke("Notepad • Newest Tag 2");
            GeminiDictationResult res2 = await run2Tcs.Task.WaitAsync(token);
            run2Returned.TrySetResult();
            return res2;
        };

        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 2.0));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 3.0));

        Assert.True(harness.State.IsProcessingDictation);
        await run1Entered.Task.WaitAsync(ct);
        await run2Entered.Task.WaitAsync(ct);

        // Run 2 finishes Gemini BEFORE Run 1 (out-of-order completion)!
        run2Tcs.SetResult(new GeminiDictationResult("second spoken", "Second spoken.", "Chat Message", "Notepad • Second", null));
        await run2Returned.Task.WaitAsync(ct);
        await Task.Yield();
        Assert.Empty(pastedOrder); // Run 2 must wait for Run 1 to paste first.

        // Run 1 finishes Gemini: Run 1 pastes first WITHOUT overwriting Run 2's pill, then Run 2 pastes second and owns the pill!
        run1Tcs.SetResult(new GeminiDictationResult("first spoken", "First spoken.", "Chat Message", "Notepad • First", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["First spoken.", "Second spoken."], pastedOrder);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Second"), harness.State.PillState);
        Assert.DoesNotContain(PillIndicatorState.Completed("Notepad • First"), harness.PillTransitions);
        Assert.DoesNotContain(PillIndicatorState.Processing("Notepad • Stale Tag 1"), harness.PillTransitions);
    }

    /// <summary>Verifies cancelling during processing cancels only the newest active run, while starting a new recording during processing leaves earlier runs intact.</summary>
    [Fact(Timeout = 5000)]
    public async Task CancelDuringProcessingCancelsOnlyNewestRunAndNewRecordingNeverCancelsEarlierProcessing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        TaskCompletionSource run1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run1Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run2Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run1Pasted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            run1Pasted.TrySetResult();
            return Task.FromResult(true);
        };

        harness.GeminiClient.ProcessAudioHandler = async (idx, _, _, token) =>
        {
            if (idx == 1)
            {
                run1Entered.TrySetResult();
                return await run1Tcs.Task.WaitAsync(token);
            }

            run2Entered.TrySetResult();
            return await run2Tcs.Task.WaitAsync(token);
        };

        // Start Run 1 and Run 2.
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await run1Entered.Task.WaitAsync(ct);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await run2Entered.Task.WaitAsync(ct);

        // Cancel via pill close button while Run 2 is active processing run -> cancels ONLY Run 2!
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal(1, harness.SoundCues.AbortCount);

        // Start a new recording (Run 3 listening) while Run 1 is STILL processing -> Run 1 must NOT be cancelled!
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.State.StartVoiceSession(locked: true);
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);

        // Run 1 finishes while Run 3 is listening -> Run 1 delivers silently without overriding listening pill!
        run1Tcs.SetResult(new GeminiDictationResult("run one", "Run one.", "Chat Message", "Notepad • Chat Message", null));
        await run1Pasted.Task.WaitAsync(ct);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        Assert.Contains(harness.Clipboard.WrittenTexts, x => x.Text == "Run one.");

        // Cancelling the live recording (Run 3) leaves no processing error.
        harness.State.CancelVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
    }

    /// <summary>Verifies failure matrix: 4xx permanent error with 6s reset, empty output with 6s reset, AAC null/throw fallback to WAV, and context capture timeout/stale-session guard.</summary>
    [Fact(Timeout = 5000)]
    public async Task FailureMatrixCoversPermanent4xxEmptyOutputEncoderFallbackAndContextTimeout()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;

        // 1. Permanent 4xx sets LastFailedDictation, CanRetryLastDictation, error pill, and resets after 6.0s.
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) =>
            throw GeminiServiceException.ApiError(403, "Model is not allowed", "PERMISSION_DENIED");

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.True(harness.State.CanRetryLastDictation);
        Assert.Equal(PillIndicatorState.Error("Service error (403): Model is not allowed"), harness.State.PillState);

        harness.Time.Advance(TimeSpan.FromSeconds(5.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 2. Empty output after cleanup -> abort cue, "Nothing came back. Try again", CanRetryLastDictation = true, 6.0s reset.
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("...", "   ", "Polished Speech", "Notepad • Polished", null));

        int abortsBefore = harness.SoundCues.AbortCount;
        harness.State.RetryLastFailedDictation();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(abortsBefore + 1, harness.SoundCues.AbortCount);
        Assert.True(harness.State.CanRetryLastDictation);
        Assert.Equal(PillIndicatorState.Error("Nothing came back. Try again"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(6.0));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 3. Encoder returning null, empty bytes, blank MIME type, OR throwing falls back to WAV seamlessly.
        harness.AudioEncoder.OutputToReturn = null;
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("wav fallback", "Wav fallback.", "Chat Message", "Notepad • Chat", null));

        harness.State.RetryLastFailedDictation();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("audio/wav", harness.GeminiClient.ProcessAudioCalls[^1].MimeType);
        Assert.False(harness.State.CanRetryLastDictation);

        harness.AudioEncoder.OutputToReturn = new EncodedAudio(ReadOnlyMemory<byte>.Empty, "audio/ogg");
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("audio/wav", harness.GeminiClient.ProcessAudioCalls[^1].MimeType);

        harness.AudioEncoder.OutputToReturn = new EncodedAudio(new byte[] { 0x4F, 0x67, 0x67, 0x53 }, "   ");
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("audio/wav", harness.GeminiClient.ProcessAudioCalls[^1].MimeType);

        harness.AudioEncoder.ExceptionToThrow = new InvalidOperationException("Opus encoder failure");
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("audio/wav", harness.GeminiClient.ProcessAudioCalls[^1].MimeType);
        harness.AudioEncoder.ExceptionToThrow = null;
        harness.AudioEncoder.OutputToReturn = new EncodedAudio(new byte[] { 0x4F, 0x67, 0x67, 0x53, 0x00, 0x02 }, "audio/ogg");

        // 4. Context capture timeout (> 180 ms) falls back to baseline without stalling processing.
        harness.ContextReader.BaselineResult = new ActiveAppContext("Cursor", "cursor.exe", "Code / IDE", processIdentifier: 2000);
        harness.ContextReader.CaptureAsyncHandler = async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new ActiveAppContext("ShouldNeverArrive", "x.exe", "General");
        };

        harness.State.StartVoiceSession(locked: true);
        Assert.Equal("Cursor", harness.State.ActiveContext.AppName);
        harness.State.FinishVoiceSession();
        harness.Time.Advance(TimeSpan.FromMilliseconds(200)); // triggers 180ms context budget timeout
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("Cursor", harness.GeminiClient.ProcessAudioCalls[^1].AppContext?.AppName);

        // 5. Stale enriched context from a cancelled session never overwrites a newer session's context.
        TaskCompletionSource<ActiveAppContext> staleCtxTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int ctxCall = 0;
        harness.ContextReader.CaptureAsyncHandler = (budget, token) =>
        {
            int n = Interlocked.Increment(ref ctxCall);
            if (n == 1)
            {
                return staleCtxTcs.Task; // deliberately ignores token to simulate slow COM/UIA return
            }

            return Task.FromResult(new ActiveAppContext("VS Code", "code.exe", "Code / IDE", windowTitle: "Session2.cs", processIdentifier: 3000));
        };

        harness.ContextReader.BaselineResult = new ActiveAppContext("OldApp", "old.exe", "General", processIdentifier: 1111);
        harness.State.StartVoiceSession(locked: true);
        harness.State.CancelVoiceSession();

        harness.ContextReader.BaselineResult = new ActiveAppContext("VS Code", "code.exe", "Code / IDE", processIdentifier: 3000);
        harness.State.StartVoiceSession(locked: true);
        Assert.Equal("Session2.cs", harness.State.ActiveContext.WindowTitle);

        staleCtxTcs.SetResult(new ActiveAppContext("StaleApp", "stale.exe", "General", windowTitle: "StaleWindow"));
        await Task.Yield();
        Assert.Equal("Session2.cs", harness.State.ActiveContext.WindowTitle);
        harness.State.CancelVoiceSession();
    }

    /// <summary>Verifies all Windows PastePolicy delivery outcomes (Elevated UIPI, Focus Lost + Focus Restore, OwnApp, AutoPasteOff, ModifierRelease, and 500ms ClipboardRestore).</summary>
    [Fact(Timeout = 5000)]
    public async Task DeliveryCoversElevatedFallbackFocusRestoreModifierWaitOwnAppSelfPasteAndClipboardRestore()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("hello", "Hello.", "Chat Message", "Notepad • Chat Message", null));

        // 1. Elevated target -> CopyOnlyElevated without SendInput.
        harness.ProcessInfo.ElevatedProcessIds.Add(5000);
        harness.State.ActiveContext = new ActiveAppContext("AdminCmd", "cmd.exe", "Code / IDE", processIdentifier: 5000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(PillIndicatorState.Completed(SystemStrings.CopiedElevatedTarget), harness.State.PillState);
        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Equal("Hello.", harness.Clipboard.WrittenTexts[^1].Text);

        // 2. Focus moved and TryRestoreTargetFocusAsync returns false -> CopyOnlyFocusLost without SendInput.
        harness.ForegroundWatcher.ForegroundMatchesTarget = false;
        harness.ForegroundWatcher.TryRestoreResult = false;
        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(1, harness.ForegroundWatcher.TryRestoreCount);
        Assert.Equal(PillIndicatorState.Completed(SystemStrings.CopiedFocusLost), harness.State.PillState);
        Assert.Empty(harness.TextInserter.ExternalPastes);

        // 3. Modifiers held, then released after 45ms; focus restored; clipboard restored after 500ms when sequence unchanged.
        ClipboardSnapshot backup = new([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("saved-clipboard\0"))]);
        harness.Clipboard.CurrentSnapshot = backup;
        harness.State.RestoreClipboardAfterPaste = true;
        harness.ForegroundWatcher.TryRestoreResult = true;
        harness.HotkeySource.AreTriggerModifiersDown = true;

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        // Advance 3 x 15ms = 45ms while modifiers stay down, then release.
        harness.Time.Advance(TimeSpan.FromMilliseconds(30));
        Assert.Empty(harness.TextInserter.ExternalPastes);
        harness.HotkeySource.AreTriggerModifiersDown = false;
        harness.Time.Advance(TimeSpan.FromMilliseconds(15));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Single(harness.TextInserter.ExternalPastes);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Chat Message"), harness.State.PillState);
        Assert.Equal(0, harness.Clipboard.RestoreCount);

        harness.Time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Equal(0, harness.Clipboard.RestoreCount);
        harness.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, harness.Clipboard.RestoreCount);
        Assert.Equal(backup, harness.Clipboard.CurrentSnapshot);

        // 4. Own app without focused text field -> CopyOnlyOwnApp (no PasteIntoOwnField).
        harness.ForegroundWatcher.IsOwnTextFieldFocused = false;
        harness.State.SelectedTab = HubTab.Transcripts;
        harness.State.ActiveContext = new ActiveAppContext("Svaram", "svaram.exe", "General", processIdentifier: harness.ProcessInfo.CurrentProcessId);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Empty(harness.TextInserter.OwnFieldPastes);
        Assert.Equal("Hello.", harness.Clipboard.WrittenTexts[^1].Text);

        // 5. Own app with focused text field on Preferences tab -> PasteIntoOwnField.
        harness.ForegroundWatcher.IsOwnTextFieldFocused = true;
        harness.State.SelectedTab = HubTab.Preferences;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Single(harness.TextInserter.OwnFieldPastes);
        Assert.Equal("Hello.", harness.TextInserter.OwnFieldPastes[0]);
    }

    /// <summary>Verifies cancellation mid-permission, mid-tail-padding, and Unicode (Hindi, Telugu, emoji, combining marks) plus large payloads.</summary>
    [Fact(Timeout = 5000)]
    public async Task MidOperationCancellationAndUnicodeAndLargePayloadsWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);
        await harness.State.InitializeAsync(ct);

        // 1. Cancel while awaiting microphone permission plays abort sound and resets cleanly.
        TaskCompletionSource<MicrophonePermissionState> permTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = token => permTcs.Task.WaitAsync(token);

        harness.State.StartVoiceSession(locked: true);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal(1, harness.SoundCues.AbortCount);

        // 2. Cancel during 0.4s tail padding aborts cleanly without stopping a subsequent recording.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.RequestPermissionHandler = null;
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.True(harness.State.PillState.IsProcessing);
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.5));
        Assert.Empty(harness.GeminiClient.ProcessAudioCalls);

        // 3. Unicode (Hindi, Telugu, emoji, combining marks) and very large transcript round-trip cleanly.
        string richUnicode = "नमस्ते తెలుగు 🚀 👩\u200D🔬 e\u0301 " + new string('अ', 4000);
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult(richUnicode, richUnicode, "Polished Speech", "Notepad • Polished", null));

        harness.State.AutoPasteIntoActiveApp = false;
        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(richUnicode, harness.State.LastOutputText);
        Assert.Equal(richUnicode, harness.State.History[0].DisplayedText);
        Assert.Equal(richUnicode, harness.Clipboard.WrittenTexts[^1].Text);
    }

    /// <summary>Verifies ordered delivery continues when an earlier run fails (both out-of-order and early-failure), and only the newest run updates the pill.</summary>
    [Fact(Timeout = 5000)]
    public async Task OrderedDeliveryWhenEarlierRunFailsStillDeliversLaterRunAndOnlyNewestUpdatesPill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        int seeded = harness.State.History.Count;
        List<string> pastedOrder = [];
        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            pastedOrder.Add(harness.Clipboard.WrittenTexts[^1].Text);
            return Task.FromResult(true);
        };

        // Case A: Run 2 finishes compose BEFORE Run 1 (out-of-order) and awaits Run 1; Run 1 then fails with 503.
        TaskCompletionSource run1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run1Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run2Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2SavedHistory = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppState.History) && harness.State.History.Count > seeded)
            {
                run2SavedHistory.TrySetResult();
            }
        };

        harness.GeminiClient.ProcessAudioHandler = async (_, call, onStatus, token) =>
        {
            if (call.AudioDurationSeconds < 2.5)
            {
                run1Entered.TrySetResult();
                return await run1Tcs.Task.WaitAsync(token);
            }

            run2Entered.TrySetResult();
            onStatus?.Invoke("Notepad • Newest Tag 2");
            return await run2Tcs.Task.WaitAsync(token);
        };

        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 2.0));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 3.0));

        await run1Entered.Task.WaitAsync(ct);
        await run2Entered.Task.WaitAsync(ct);

        run2Tcs.SetResult(new GeminiDictationResult("second spoken", "Second spoken.", "Chat Message", "Notepad • Second", null));
        await run2SavedHistory.Task.WaitAsync(ct);
        Assert.Empty(pastedOrder); // Run 2 waits behind Run 1 before pasting.

        run1Tcs.SetException(GeminiServiceException.ApiError(503, "overloaded"));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["Second spoken."], pastedOrder);
        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Equal("Second spoken.", harness.State.History[0].DisplayedText);
        Assert.DoesNotContain(harness.PillTransitions, p => p.IsError);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Second"), harness.State.PillState);

        harness.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Case B: Run 1 fails BEFORE Run 2 finishes Gemini -> Run 1 sets retry without overriding Run 2's pill, then Run 2 delivers and clears retry.
        using StateTestHarness harnessB = new();
        await harnessB.State.InitializeAsync(ct);
        List<string> pastedOrderB = [];
        harnessB.TextInserter.SendPasteHandler = (_, _) =>
        {
            pastedOrderB.Add(harnessB.Clipboard.WrittenTexts[^1].Text);
            return Task.FromResult(true);
        };

        TaskCompletionSource run3Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run4Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run3Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run4Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run3FailedObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harnessB.State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppState.CanRetryLastDictation) && harnessB.State.CanRetryLastDictation)
            {
                run3FailedObserved.TrySetResult();
            }
        };

        harnessB.GeminiClient.ProcessAudioHandler = async (_, call, _, token) =>
        {
            if (call.AudioDurationSeconds < 2.5)
            {
                run3Entered.TrySetResult();
                return await run3Tcs.Task.WaitAsync(token);
            }

            run4Entered.TrySetResult();
            return await run4Tcs.Task.WaitAsync(token);
        };

        harnessB.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harnessB.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 2.0));
        harnessB.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 3.0));
        await run3Entered.Task.WaitAsync(ct);
        await run4Entered.Task.WaitAsync(ct);

        run3Tcs.SetException(GeminiServiceException.ApiError(400, "bad payload"));
        await run3FailedObserved.Task.WaitAsync(ct);
        Assert.True(harnessB.State.CanRetryLastDictation);
        Assert.True(harnessB.State.PillState.IsProcessing);

        run4Tcs.SetResult(new GeminiDictationResult("fourth spoken", "Fourth spoken.", "Chat Message", "Notepad • Fourth", null));
        Assert.True(await harnessB.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["Fourth spoken."], pastedOrderB);
        Assert.False(harnessB.State.CanRetryLastDictation);
        Assert.DoesNotContain(harnessB.PillTransitions, p => p.IsError);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Fourth"), harnessB.State.PillState);
        harnessB.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harnessB.State.PillState);
    }

    /// <summary>Verifies ordered delivery continues when an earlier run returns empty output, without overwriting the newer run's pill.</summary>
    [Fact(Timeout = 5000)]
    public async Task OrderedDeliveryWhenEarlierRunReturnsEmptyOutputStillDeliversLaterRunAndOnlyNewestUpdatesPill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        int seeded = harness.State.History.Count;
        List<string> pastedOrder = [];
        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            pastedOrder.Add(harness.Clipboard.WrittenTexts[^1].Text);
            return Task.FromResult(true);
        };

        // Case A: Out-of-order — Run 2 finishes compose first and awaits Run 1; Run 1 then returns empty output.
        TaskCompletionSource run1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run1Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run2Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2SavedHistory = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppState.History) && harness.State.History.Count > seeded)
            {
                run2SavedHistory.TrySetResult();
            }
        };

        harness.GeminiClient.ProcessAudioHandler = async (_, call, _, token) =>
        {
            if (call.AudioDurationSeconds < 2.5)
            {
                run1Entered.TrySetResult();
                return await run1Tcs.Task.WaitAsync(token);
            }

            run2Entered.TrySetResult();
            return await run2Tcs.Task.WaitAsync(token);
        };

        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 2.0));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 3.0));
        await run1Entered.Task.WaitAsync(ct);
        await run2Entered.Task.WaitAsync(ct);

        run2Tcs.SetResult(new GeminiDictationResult("later valid", "Later valid.", "Chat Message", "Notepad • Valid", null));
        await run2SavedHistory.Task.WaitAsync(ct);
        Assert.Empty(pastedOrder);

        run1Tcs.SetResult(new GeminiDictationResult("...", "   ", "Polished Speech", "Notepad • Polished", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(1, harness.SoundCues.AbortCount);
        Assert.Equal(["Later valid."], pastedOrder);
        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Equal("Later valid.", harness.State.History[0].DisplayedText);
        Assert.DoesNotContain(harness.PillTransitions, p => p.IsError);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Valid"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Case B: Run 1 returns empty output BEFORE Run 2 finishes Gemini -> retry held until Run 2 succeeds; pill never flashes empty-output error.
        using StateTestHarness harnessB = new();
        await harnessB.State.InitializeAsync(ct);
        List<string> pastedOrderB = [];
        harnessB.TextInserter.SendPasteHandler = (_, _) =>
        {
            pastedOrderB.Add(harnessB.Clipboard.WrittenTexts[^1].Text);
            return Task.FromResult(true);
        };

        TaskCompletionSource run3Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run4Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run3Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run4Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run3EmptyObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harnessB.State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppState.CanRetryLastDictation) && harnessB.State.CanRetryLastDictation)
            {
                run3EmptyObserved.TrySetResult();
            }
        };

        harnessB.GeminiClient.ProcessAudioHandler = async (_, call, _, token) =>
        {
            if (call.AudioDurationSeconds < 2.5)
            {
                run3Entered.TrySetResult();
                return await run3Tcs.Task.WaitAsync(token);
            }

            run4Entered.TrySetResult();
            return await run4Tcs.Task.WaitAsync(token);
        };

        harnessB.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harnessB.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 2.0));
        harnessB.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 3.0));
        await run3Entered.Task.WaitAsync(ct);
        await run4Entered.Task.WaitAsync(ct);

        run3Tcs.SetResult(new GeminiDictationResult(string.Empty, string.Empty, "Polished Speech", "Notepad • Empty", null));
        await run3EmptyObserved.Task.WaitAsync(ct);
        Assert.True(harnessB.State.CanRetryLastDictation);
        Assert.True(harnessB.State.PillState.IsProcessing);

        run4Tcs.SetResult(new GeminiDictationResult("later after empty", "Later after empty.", "Chat Message", "Notepad • After Empty", null));
        Assert.True(await harnessB.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["Later after empty."], pastedOrderB);
        Assert.False(harnessB.State.CanRetryLastDictation);
        Assert.DoesNotContain(harnessB.PillTransitions, p => p.IsError);
        Assert.Equal(PillIndicatorState.Completed("Notepad • After Empty"), harnessB.State.PillState);
        harnessB.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harnessB.State.PillState);
    }

    /// <summary>Verifies ordered delivery and pill ownership when an earlier run is cancelled through the pill close button.</summary>
    [Fact(Timeout = 5000)]
    public async Task OrderedDeliveryWhenEarlierRunIsCancelledThroughPillStillDeliversLaterRunAndOnlyNewestUpdatesPill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        int seeded = harness.State.History.Count;
        List<string> pastedOrder = [];
        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            pastedOrder.Add(harness.Clipboard.WrittenTexts[^1].Text);
            return Task.FromResult(true);
        };

        // Case A: Run 1 is cancelled through the pill while in flight, and Run 2 starts immediately before Run 1 finishes unwinding.
        TaskCompletionSource run1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run1UnwindGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource run2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> run2Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.GeminiClient.ProcessAudioHandler = async (idx, _, _, token) =>
        {
            if (idx == 1)
            {
                run1Entered.TrySetResult();
                await run1UnwindGate.Task.WaitAsync(ct);
                token.ThrowIfCancellationRequested();
                return new GeminiDictationResult("stale one", "Stale one.", "Chat Message", "Notepad • Stale", null);
            }

            run2Entered.TrySetResult();
            return await run2Tcs.Task.WaitAsync(token);
        };

        harness.State.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await run1Entered.Task.WaitAsync(ct);

        // Cancel Run 1 via pill close button, then immediately start Run 2 while Run 1 is still unwinding.
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        harness.PillTransitions.Clear();
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await run2Entered.Task.WaitAsync(ct);

        run1UnwindGate.SetResult();
        run2Tcs.SetResult(new GeminiDictationResult("run two", "Run two.", "Chat Message", "Notepad • Two", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["Run two."], pastedOrder);
        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Equal("Run two.", harness.State.History[0].DisplayedText);
        Assert.DoesNotContain(PillIndicatorState.Resting, harness.PillTransitions);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Two"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Case B: Run 1 and Run 2 are queued; Run 2 (newest) is cancelled through the pill -> Run 1 still delivers silently, and Run 3 updates only its own pill.
        pastedOrder.Clear();
        int historyBeforeCaseB = harness.State.History.Count;
        TaskCompletionSource firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource thirdEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> firstTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> secondTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<GeminiDictationResult> thirdTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource firstPasted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            string latestText = harness.Clipboard.WrittenTexts[^1].Text;
            pastedOrder.Add(latestText);
            if (latestText == "First kept.")
            {
                firstPasted.TrySetResult();
            }

            return Task.FromResult(true);
        };

        harness.GeminiClient.ProcessAudioHandler = async (idx, _, _, token) =>
        {
            return idx switch
            {
                3 => await WaitAndReturn(firstEntered, firstTcs, token),
                4 => await WaitAndReturn(secondEntered, secondTcs, token),
                _ => await WaitAndReturn(thirdEntered, thirdTcs, token),
            };
        };

        static async Task<GeminiDictationResult> WaitAndReturn(
            TaskCompletionSource entered,
            TaskCompletionSource<GeminiDictationResult> gate,
            CancellationToken token)
        {
            entered.TrySetResult();
            return await gate.Task.WaitAsync(token);
        }

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await firstEntered.Task.WaitAsync(ct);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await secondEntered.Task.WaitAsync(ct);

        // Pill close cancels Run 2 (newest) while Run 1 remains in flight.
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Start Run 3 while Run 1 is still running; Run 1 delivers silently before Run 3 and never updates Run 3's pill.
        harness.PillTransitions.Clear();
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await thirdEntered.Task.WaitAsync(ct);

        firstTcs.SetResult(new GeminiDictationResult("first kept", "First kept.", "Chat Message", "Notepad • First Kept", null));
        await firstPasted.Task.WaitAsync(ct);
        Assert.True(harness.State.PillState.IsProcessing);
        Assert.DoesNotContain(PillIndicatorState.Completed("Notepad • First Kept"), harness.PillTransitions);

        thirdTcs.SetResult(new GeminiDictationResult("third spoken", "Third spoken.", "Chat Message", "Notepad • Third", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(["First kept.", "Third spoken."], pastedOrder);
        Assert.Equal(historyBeforeCaseB + 2, harness.State.History.Count);
        Assert.DoesNotContain(PillIndicatorState.Completed("Notepad • First Kept"), harness.PillTransitions);
        Assert.Equal(PillIndicatorState.Completed("Notepad • Third"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
    }

    /// <summary>Verifies AppState encodes off the UI thread, handles mid-encode cancellation, and wires real OpusOggEncoder with WAV fallback.</summary>
    [Fact(Timeout = 5000)]
    public async Task EncodeRunsOffUiThreadSupportsCancellationAndWiresRealOpusWithWavFallback()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;

        // 1. Run ProcessCapturedAudio on a dedicated non-thread-pool UI thread and block encoder until caller returns.
        using ManualResetEventSlim encodeEntered = new(false);
        using ManualResetEventSlim releaseEncode = new(false);
        int encodeThreadId = -1;
        bool encodeIsThreadPool = false;

        harness.AudioEncoder.EncodeHandler = _ =>
        {
            encodeThreadId = Environment.CurrentManagedThreadId;
            encodeIsThreadPool = Thread.CurrentThread.IsThreadPoolThread;
            encodeEntered.Set();
            releaseEncode.Wait(TimeSpan.FromSeconds(4));
            return new EncodedAudio(new byte[] { 0x4F, 0x67, 0x67, 0x53, 0x00, 0x02 }, AudioDefaults.OpusOggMimeType);
        };

        int uiThreadId = -1;
        bool callerReturnedBeforeEncodeFinished = false;
        Thread uiThread = new(() =>
        {
            uiThreadId = Environment.CurrentManagedThreadId;
            harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
            callerReturnedBeforeEncodeFinished = !releaseEncode.IsSet;
        })
        {
            IsBackground = true,
        };
        uiThread.Start();
        uiThread.Join();

        Assert.True(callerReturnedBeforeEncodeFinished);
        Assert.True(encodeEntered.Wait(TimeSpan.FromSeconds(4), ct));
        Assert.NotEqual(uiThreadId, encodeThreadId);
        Assert.True(encodeIsThreadPool);

        // Cancel mid-encode via pill close -> compose is skipped and pill returns to Resting once worker unwinds.
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        releaseEncode.Set();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Empty(harness.GeminiClient.ProcessAudioCalls);

        // 2. Real OpusOggEncoder wired into AppState sends valid audio/ogg on normal + Enhance flows and falls back on invalid WAV.
        using StateTestHarness realHarness = new();
        using AppState realOpusState = new(
            realHarness.Settings,
            realHarness.HistoryStore,
            realHarness.UsageStore,
            realHarness.DictionaryStore,
            realHarness.StudioDraftStore,
            realHarness.GeminiClient,
            realHarness.AudioCapture,
            new OpusOggEncoder(),
            realHarness.SoundCues,
            realHarness.HotkeySource,
            realHarness.ContextReader,
            realHarness.TextInserter,
            realHarness.Clipboard,
            realHarness.ForegroundWatcher,
            realHarness.ProcessInfo,
            realHarness.Time,
            realHarness.Dispatcher,
            enableSystemMonitors: false,
            exchangeRateService: realHarness.ExchangeRateService,
            secretStore: realHarness.SecretStore,
            localModelStore: realHarness.LocalModelStore,
            localEngineSupervisor: realHarness.LocalEngineSupervisor,
            ollamaFormatter: realHarness.OllamaFormatter);
        await realOpusState.InitializeAsync(ct);
        realOpusState.AutoPasteIntoActiveApp = false;

        realOpusState.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(seconds: 1.5));
        Assert.True(await realOpusState.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        RecordedGeminiAudioCall dictateCall = Assert.Single(realHarness.GeminiClient.ProcessAudioCalls);
        Assert.Equal("audio/ogg", dictateCall.MimeType);
        OggOpusTestValidator.Validate(dictateCall.AudioData);

        // Enhance branch also carries encoded audio/ogg bytes.
        Guid recordId = realOpusState.History[0].Id;
        realOpusState.StartEnhancingPrompt(recordId);
        realHarness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture(seconds: 1.0);
        realOpusState.FinishVoiceSession();
        Assert.True(await realOpusState.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(2, realHarness.GeminiClient.ProcessAudioCalls.Count);
        Assert.Equal("audio/ogg", realHarness.GeminiClient.ProcessAudioCalls[1].MimeType);
        OggOpusTestValidator.Validate(realHarness.GeminiClient.ProcessAudioCalls[1].AudioData);

        // Invalid WAV causes real OpusOggEncoder to return null, triggering seamless audio/wav fallback.
        byte[] nonWav = Enumerable.Repeat((byte)0x55, 2000).ToArray();
        realOpusState.ProcessCapturedAudio(new AudioCaptureResult(nonWav, 1.0, true, -10.0f, -20.0f));
        Assert.True(await realOpusState.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("audio/wav", realHarness.GeminiClient.ProcessAudioCalls[2].MimeType);
        Assert.Equal(nonWav, realHarness.GeminiClient.ProcessAudioCalls[2].AudioData);
    }
}
