using System.Collections.ObjectModel;
using System.Text;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double EnhanceCompletedPillResetSeconds = 1.8; // macOS: AppState+VoiceSession.runEnhanceSessionBranch schedulePillReset(after: 1.8)

    /// <summary>Returns whether follow-up speech contains at least one Unicode letter rather than noise or digits.</summary>
    // macOS: AppState+VoiceSession.isMeaningfulFollowUp
    public static bool IsMeaningfulFollowUp(string speech)
    {
        if (string.IsNullOrEmpty(speech))
        {
            return false;
        }

        foreach (Rune rune in speech.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Starts, finishes, cancels, or switches a voice Enhance follow-up recording for <paramref name="recordId"/>.</summary>
    // macOS: AppState.toggleEnhancePrompt
    public void ToggleEnhancePrompt(Guid recordId)
    {
        if (_disposed)
        {
            return;
        }

        if (_audioCapture.IsRecording)
        {
            if (EnhancingRecordId == recordId)
            {
                FinishVoiceSession();
            }
            else
            {
                CancelVoiceSession();
                StartEnhancingPrompt(recordId);
            }
        }
        else if (_micPermissionTask is not null || _isStartingSession)
        {
            CancelVoiceSession();
        }
        else
        {
            StartEnhancingPrompt(recordId);
        }
    }

    /// <summary>Starts a locked voice session targeting <paramref name="recordId"/> for follow-up enhancement.</summary>
    // macOS: AppState.startEnhancingPrompt
    public void StartEnhancingPrompt(Guid recordId)
    {
        if (_disposed
            || _audioCapture.IsRecording
            || _isStartingSession
            || _isFinishingSession
            || _micPermissionTask is not null
            || !ContainsHistoryRecord(recordId))
        {
            return;
        }

        EnhancingRecordId = recordId;
        StartVoiceSession(locked: true);
    }

    internal void BeginEnhanceTransformState(Guid? targetId)
    {
        if (targetId is not { } recordId)
        {
            return;
        }

        // Windows: Cancel any in-flight variant rewrite for the same record so a stale pre-enhance rewrite
        // cannot clear TransformingRecordIds early or overwrite the enhanced output.
        CancelTransformTask(recordId, keepIfEnhancing: false);

        bool idsChanged = false;
        bool primaryChanged = false;
        using (_transformLock.EnterScope())
        {
            _activeEnhanceTargetId = recordId;
            if (_transformingRecordIds.Add(recordId))
            {
                _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>(_transformingRecordIds));
                idsChanged = true;
            }

            if (_transformingRecordId != recordId)
            {
                _transformingRecordId = recordId;
                primaryChanged = true;
            }
        }

        NotifyTransformPropertiesChanged(idsChanged, primaryChanged);
    }

    internal void ClearEnhanceTransformState(Guid? targetId, Guid? processingRunId = null)
    {
        if (targetId is null)
        {
            return;
        }

        Guid recordId = targetId.Value;
        bool idsChanged = false;
        bool primaryChanged = false;

        using (_transformLock.EnterScope())
        {
            if (processingRunId is not null && _activeEnhanceRunId != processingRunId)
            {
                return;
            }

            if (_transformingRecordIds.Remove(recordId))
            {
                _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>(_transformingRecordIds));
                idsChanged = true;
            }

            if (_transformingRecordId == recordId)
            {
                Guid? nextPrimary = GetFirstTransformingRecordIdLocked();
                if (_transformingRecordId != nextPrimary)
                {
                    _transformingRecordId = nextPrimary;
                    primaryChanged = true;
                }
            }

            if (_activeEnhanceTargetId == recordId)
            {
                _activeEnhanceTargetId = null;
                _activeEnhanceRunId = null;
            }
        }

        NotifyTransformPropertiesChanged(idsChanged, primaryChanged);
    }

    private async Task RunEnhanceSessionBranchAsync(
        Guid targetId,
        EncodedAudio preparedAudio,
        double wavDuration,
        double captureDuration,
        IReadOnlyList<string> dictionaryTerms,
        ActiveAppContext currentContext,
        Guid processingRunId,
        DateTimeOffset startClock,
        CancellationToken cancellationToken)
    {
        if (!TryGetHistoryRecord(targetId, out DictationRecord? initialRecord) || initialRecord is null)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (OwnsPill(processingRunId))
                {
                    ActiveContext = EmptyWindowsContext;
                    PillState = PillIndicatorState.Resting;
                }
            }, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        await _uiDispatcher.InvokeAsync(() =>
        {
            if (OwnsPill(processingRunId))
            {
                PillState = PillIndicatorState.Processing("Enhancing prompt");
            }
        }, CancellationToken.None).ConfigureAwait(false);

        ComposeDictationResult result = await _composeClient.ProcessAudioAsync(
            audioData: preparedAudio.Bytes,
            audioDurationSeconds: wavDuration,
            mimeType: preparedAudio.MimeType,
            speechDurationSeconds: double.IsFinite(captureDuration) && captureDuration >= 0.0 ? captureDuration : null,
            mode: OutputMode.Direct,
            skipPolishing: true,
            customSystemInstruction: string.Empty,
            appContext: NormalizeContextForCompose(ActiveAppContext.Empty),
            dictionaryTerms: dictionaryTerms,
            includeCursorContext: true,
            enableDynamicPersona: true,
            onStatusUpdate: status =>
            {
                _uiDispatcher.Enqueue(() =>
                {
                    if (OwnsPill(processingRunId) && PillState.IsProcessing)
                    {
                        PillState = PillIndicatorState.Processing(status);
                    }
                });
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        string newSpeech = (result.OriginalTranscript ?? string.Empty).Trim();
        if (!IsMeaningfulFollowUp(newSpeech))
        {
            _soundCues.Abort();
            EmitLog("enhance_no_meaningful_speech");
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (OwnsPill(processingRunId))
                {
                    PillState = PillIndicatorState.Resting;
                    ActiveContext = EmptyWindowsContext;
                }
            }, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        if (!TryGetHistoryRecord(targetId, out DictationRecord? targetRecord) || targetRecord is null)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (OwnsPill(processingRunId))
                {
                    ActiveContext = EmptyWindowsContext;
                    PillState = PillIndicatorState.Resting;
                }
            }, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        string combinedTranscript = $"{targetRecord.OriginalTranscript}\n\n[Additional Context]: {newSpeech}";
        OutputMode mode = targetRecord.ActiveMode;
        ActiveAppContext preservedContext = targetRecord.TargetAppContext;
        ActiveAppContext recordContext = preservedContext == ActiveAppContext.Empty ? currentContext : preservedContext;
        ActiveAppContext composeRecordContext = NormalizeContextForCompose(recordContext);

        string updatedOutput;
        string? updatedActionTag = targetRecord.ActionTag;
        int rewritePromptTokens = 0;
        int rewriteOutputTokens = 0;
        string activeInstruction = Instruction(mode);

        if (mode == OutputMode.Direct)
        {
            updatedOutput = combinedTranscript;
        }
        else
        {
            (updatedOutput, string? resolvedTag, GeminiUsageMetadata? smartUsage) = await ExecuteTextTransformAsync(
                sourceText: combinedTranscript,
                mode: mode,
                composeContext: composeRecordContext,
                customInstruction: activeInstruction,
                dictionaryTerms: dictionaryTerms,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(resolvedTag))
            {
                updatedActionTag = resolvedTag;
            }

            if (mode == OutputMode.SmartContextual && smartUsage is { } usage)
            {
                rewritePromptTokens = usage.PromptTokenCount;
                rewriteOutputTokens = usage.BillableOutputTokenCount;
            }
            else
            {
                rewritePromptTokens = GeminiPricingEstimator.EstimateTextTokens(combinedTranscript) + 120;
                rewriteOutputTokens = Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(updatedOutput));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        string cleanOutput = OutputCleanup.SanitizeFinalOutput(
            raw: updatedOutput,
            mode: mode,
            appContext: recordContext,
            customInstruction: activeInstruction,
            spokenOrSourceText: combinedTranscript);

        int audioToks = GeminiPricingEstimator.EstimateAudioTokens(captureDuration);
        int sttPromptTokens = (result.Usage?.PromptTokenCount ?? 0) > 0
            ? result.Usage!.PromptTokenCount
            : audioToks + 120;
        int sttOutputTokens = (result.Usage?.CandidatesTokenCount ?? 0) > 0
            ? Math.Max(1, result.Usage!.BillableOutputTokenCount)
            : Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(newSpeech));
        int totalPromptTokens = sttPromptTokens + rewritePromptTokens;
        int totalOutputTokens = sttOutputTokens + rewriteOutputTokens;
        int additionalInputTokens = Math.Max(0, totalPromptTokens - audioToks);
        double enhanceCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: totalPromptTokens,
            actualCandidateTokens: totalOutputTokens,
            audioDurationSeconds: captureDuration,
            inputTokens: additionalInputTokens,
            outputTokens: totalOutputTokens);

        int followUpWords = GeminiPricingEstimator.CountWords(newSpeech);
        await _uiDispatcher.InvokeAsync(() =>
        {
            if (_disposed || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (!TryGetHistoryRecord(targetId, out DictationRecord? latest) || latest is null)
            {
                if (OwnsPill(processingRunId))
                {
                    ActiveContext = EmptyWindowsContext;
                    PillState = PillIndicatorState.Resting;
                }

                return;
            }

            DictationRecord updatedRecord = latest.WithVariant(mode, cleanOutput) with
            {
                OriginalTranscript = combinedTranscript,
                ActionTag = updatedActionTag,
                DurationSeconds = latest.DurationSeconds + captureDuration,
                IsShowingOriginal = false,
                PromptTokens = (latest.PromptTokens ?? 0) + totalPromptTokens,
                CandidateTokens = (latest.CandidateTokens ?? 0) + totalOutputTokens,
                EstimatedCostUsd = (latest.EstimatedCostUsd ?? 0.0) + enhanceCost,
            };

            ReplaceHistoryRecord(targetId, _ => updatedRecord);
            QueueSaveHistory();
            CopyRecord(updatedRecord);

            RecordUsageEvent(
                audioDurationSeconds: captureDuration,
                inputTokens: additionalInputTokens,
                outputTokens: totalOutputTokens,
                wordCount: followUpWords,
                isPolished: mode != OutputMode.Direct,
                modelStt: GeminiModelInfo.TranscriptionModelId,
                modelRewriter: mode == OutputMode.Direct ? null : GeminiModelInfo.RewritingModelId,
                estimatedCostUsd: enhanceCost);

            ActiveContext = EmptyWindowsContext;
            if (OwnsPill(processingRunId))
            {
                PillState = PillIndicatorState.Completed("Prompt enhanced and copied");
                ReleaseProcessingOwnershipAndSchedulePillReset(
                    processingRunId,
                    TimeSpan.FromSeconds(EnhanceCompletedPillResetSeconds));
            }
        }, CancellationToken.None).ConfigureAwait(false);

        EmitLog("enhance_completed", durationMs: ElapsedMs(startClock), wordCount: followUpWords);
    }
}
