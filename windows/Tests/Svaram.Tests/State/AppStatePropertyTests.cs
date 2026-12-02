using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Property tests verifying AppState lifecycle invariants across arbitrary hotkey, cancel, and time sequences.</summary>
public sealed class AppStatePropertyTests
{
    private enum LifecycleStep : byte
    {
        HotkeyPressToggle,
        HotkeyPromoteToLocked,
        EscKey,
        HotkeyCancel,
        UiToggle,
        UiCancel,
        FinishSession,
        PreviewPill,
        RetryLast,
        SilenceTimeout,
        MicInterrupted,
        AdvanceShortTime,
        AdvanceLongTime,
    }

    /// <summary>Verifies random sequences of hotkey presses, Esc, cancels, and time advances never throw, never stick the pill outside Resting, and never deliver a dictation twice.</summary>
    [Property(MaxTest = 1000)]
    public async Task RandomLifecycleSequencesNeverThrowNeverStickPillAndNeverDeliverTwice(
        byte[] rawSteps,
        bool enableTailPadding,
        bool composeFailsInitially,
        bool studioTarget)
    {
        byte[] steps = rawSteps is { Length: > 0 } ? rawSteps : [0, 6, 12];
        if (steps.Length > 32)
        {
            steps = steps[..32];
        }

        using StateTestHarness harness = new(enableSystemMonitors: enableTailPadding);
        AppState state = harness.State;
        state.AutoPasteIntoActiveApp = true;
        state.SelectedMode = OutputMode.Direct;
        state.ActiveContext = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);

        int nextUtteranceId = 0;
        int currentUtteranceId = 0;
        bool failFirstAttempt = composeFailsInitially;
        List<string> deliveredTokens = [];
        HashSet<string> failedTokensSeen = [];

        harness.AudioCapture.StartHandler = _ =>
        {
            currentUtteranceId = Interlocked.Increment(ref nextUtteranceId);
            byte[] wav = StateTestHarness.MakeSpeechWav(1.0);
            harness.AudioCapture.NextStopResult = new AudioCaptureResult(wav, Duration: 1.0, HasDetectedSpeech: true, PeakPower: -6, AveragePower: -18);
            return Task.CompletedTask;
        };

        harness.ComposeClient.ProcessAudioHandler = (_, call, _, _) =>
        {
            // Encode fallback keeps WAV length or uses FakeAudioEncoder; correlate token deterministically via sequence.
            int tokenId = currentUtteranceId > 0 ? currentUtteranceId : Interlocked.Increment(ref nextUtteranceId);
            string token = $"utterance-{tokenId}-{Guid.NewGuid():N}";
            if (failFirstAttempt)
            {
                failFirstAttempt = false;
                failedTokensSeen.Add(token);
                throw ComposeServiceException.ApiError(503, "transient");
            }

            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: token,
                StructuredOutput: token,
                ActionTag: "Chat Message",
                DisplayStatus: "Notepad • Chat Message",
                Usage: new GeminiUsageMetadata(100, 10, 110),
                PromptVersion: "2026-11-30.1"));
        };

        harness.TextInserter.SendPasteHandler = (_, _) =>
        {
            if (harness.Clipboard.WrittenTexts.Count > 0)
            {
                deliveredTokens.Add(harness.Clipboard.WrittenTexts[^1].Text);
            }

            return Task.FromResult(true);
        };

        DictationTarget? explicitTarget = studioTarget ? DictationTarget.Studio : null;

        foreach (byte raw in steps)
        {
            LifecycleStep step = (LifecycleStep)(raw % 13);
            switch (step)
            {
                case LifecycleStep.HotkeyPressToggle:
                    if (harness.AudioCapture.IsRecording)
                    {
                        harness.HotkeySource.RaiseStopRequested();
                    }
                    else
                    {
                        state.StartVoiceSession(locked: true, target: explicitTarget);
                    }

                    break;

                case LifecycleStep.HotkeyPromoteToLocked:
                    harness.HotkeySource.RaisePromoteToLockedRequested();
                    break;

                case LifecycleStep.EscKey:
                    harness.HotkeySource.SimulateKeyEvent(new HotkeyKeyEvent(
                        VirtualKeys.Escape,
                        1,
                        IsKeyDown: true,
                        IsExtended: false,
                        IsInjected: false,
                        Timestamp: harness.Time.GetUtcNow()));
                    break;

                case LifecycleStep.HotkeyCancel:
                    harness.HotkeySource.RaiseCancelRequested();
                    break;

                case LifecycleStep.UiToggle:
                    state.ToggleVoiceSessionFromUi();
                    break;

                case LifecycleStep.UiCancel:
                    state.CancelVoiceSession();
                    break;

                case LifecycleStep.FinishSession:
                    state.FinishVoiceSession();
                    break;

                case LifecycleStep.PreviewPill:
                    if (!harness.AudioCapture.IsRecording && !state.IsProcessingDictation)
                    {
                        state.PreviewFloatingPill(durationSeconds: 1.5);
                    }

                    break;

                case LifecycleStep.RetryLast:
                    state.RetryLastFailedDictation();
                    break;

                case LifecycleStep.SilenceTimeout:
                    if (harness.AudioCapture.IsRecording)
                    {
                        harness.AudioCapture.RaiseSilenceTimedOut();
                    }

                    break;

                case LifecycleStep.MicInterrupted:
                    if (harness.AudioCapture.IsRecording)
                    {
                        harness.AudioCapture.RaiseInterrupted();
                    }

                    break;

                case LifecycleStep.AdvanceShortTime:
                    harness.Time.Advance(TimeSpan.FromMilliseconds(450));
                    break;

                case LifecycleStep.AdvanceLongTime:
                    harness.Time.Advance(TimeSpan.FromSeconds(7));
                    break;
            }
        }

        // Settle any remaining active recording/tail-padding and advance past all reset delays (max 6.0s).
        if (harness.AudioCapture.IsRecording)
        {
            state.CancelVoiceSession();
        }

        harness.Time.Advance(TimeSpan.FromSeconds(1));
        bool settled = await state.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(10));
        Assert.True(settled);

        harness.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(PillIndicatorState.Resting, state.PillState);
        Assert.False(state.IsProcessingDictation);
        Assert.False(state.ShouldShowFloatingPill);

        // No delivered dictation may ever be delivered twice.
        Assert.Equal(deliveredTokens.Count, deliveredTokens.Distinct(StringComparer.Ordinal).Count());
        if (studioTarget && state.History.Count > 0)
        {
            string[] historyOutputs = state.History.Select(r => r.DisplayedText).ToArray();
            Assert.Equal(historyOutputs.Length, historyOutputs.Distinct(StringComparer.Ordinal).Count());
        }
    }
}
