using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.State;

public sealed partial class AppState
{
    private PendingDictation? _lastFailedDictation;

    /// <summary>Processes an already-captured audio buffer using the current mode and context.</summary>
    // macOS: AppState+VoiceSession.processCapturedAudio
    public void ProcessCapturedAudio(AudioCaptureResult capture, DictationTarget target = DictationTarget.External)
    {
        ArgumentNullException.ThrowIfNull(capture);
        if (_disposed)
        {
            return;
        }

        CancelStatusReset();
        ActiveDictationTarget = target;
        if (target == DictationTarget.Studio)
        {
            ActiveContext = ActiveAppContext.Studio;
        }

        Guid? targetEnhanceId = EnhancingRecordId;
        EnhancingRecordId = null;
        BeginEnhanceTransformState(targetEnhanceId);

        PendingDictation job = MakePendingDictation(capture);
        PillState = PillIndicatorState.Processing(InitialProcessingStatus(targetEnhanceId, job.Mode, job.Context));
        StartProcessing(job, targetEnhanceId, pendingContextTask: null);
    }

    /// <summary>Retries the last failed dictation held in memory and clears it on success.</summary>
    // macOS: AppState+VoiceSession.retryLastFailedDictation
    public void RetryLastFailedDictation()
    {
        if (_disposed
            || _lastFailedDictation is not { } job
            || _audioCapture.IsRecording
            || _isStartingSession
            || _isFinishingSession
            || _micPermissionTask is not null)
        {
            return;
        }

        SetLastFailedDictation(null);
        CancelStatusReset();
        ActiveDictationTarget = job.Target;
        PillState = PillIndicatorState.Processing(InitialProcessingStatus(targetEnhanceId: null, job.Mode, job.Context));
        StartProcessing(job, targetEnhanceId: null, pendingContextTask: null);
    }

    /// <summary>Waits until every in-flight dictation completes or <paramref name="timeout"/> expires.</summary>
    // macOS: AppState+VoiceSession.waitForPendingDictations
    public async Task<bool> WaitForPendingDictationsAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Task idleTask;
        using (_processingLock.EnterScope())
        {
            if (_inFlightProcessingRunIds.Count == 0)
            {
                return true;
            }

            idleTask = _allDictationsIdleTcs.Task;
        }

        if (timeout <= TimeSpan.Zero)
        {
            return !IsProcessingDictation;
        }

        using CancellationTokenSource delayCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
        Task delayTask = Task.Delay(timeout, _timeProvider, delayCts.Token);
        Task winner = await Task.WhenAny(idleTask, delayTask).ConfigureAwait(false);
        await delayCts.CancelAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return ReferenceEquals(winner, idleTask) || !IsProcessingDictation;
    }

    private PendingDictation MakePendingDictation(AudioCaptureResult capture) =>
        new(
            Capture: capture,
            Mode: SelectedMode,
            TranscriptionSource: TranscriptionSource,
            FormatterSource: EffectiveFormatterSource,
            LocalAsrModelId: SelectedLocalAsrModelId,
            ActiveModelLabel: ActiveRecordModelLabel,
            ModelId: EffectiveModelId,
            ApiKey: _apiKey.Trim(),
            CustomInstruction: Instruction(SelectedMode),
            DictionaryTerms: DictionaryTerms,
            Context: ActiveContext,
            Target: ActiveDictationTarget);

    private static string InitialProcessingStatus(Guid? targetEnhanceId, OutputMode mode, ActiveAppContext context)
    {
        if (targetEnhanceId is not null)
        {
            return "Enhancing prompt";
        }

        if (mode == OutputMode.Direct)
        {
            return "Transcribing speech";
        }

        if (mode == OutputMode.SmartContextual)
        {
            string appName = string.IsNullOrWhiteSpace(context.AppName) ? "Active App" : context.AppName;
            return $"Formatting for {appName}";
        }

        return mode.GetProcessingStatusText();
    }

    private void StartProcessing(
        PendingDictation job,
        Guid? targetEnhanceId,
        Task<ActiveAppContext?>? pendingContextTask)
    {
        DateTimeOffset startClock = _timeProvider.GetUtcNow();
        Guid processingRunId = Guid.NewGuid();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        Task? previousTask;

        using (_processingLock.EnterScope())
        {
            previousTask = _activeProcessingTask;
            _activeProcessingRunId = processingRunId;
            _activeProcessingCts = runCts;
            if (_inFlightProcessingRunIds.Count == 0)
            {
                _allDictationsIdleTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            _inFlightProcessingRunIds.Add(processingRunId);
        }

        if (targetEnhanceId is not null)
        {
            using (_transformLock.EnterScope())
            {
                _activeEnhanceRunId = processingRunId;
            }
        }

        Task runTask = ProcessDictationRunAsync(job, targetEnhanceId, pendingContextTask, processingRunId, previousTask, startClock, runCts);
        using (_processingLock.EnterScope())
        {
            if (_activeProcessingRunId == processingRunId && !runTask.IsCompleted)
            {
                _activeProcessingTask = runTask;
            }
            else if (_activeProcessingRunId == processingRunId && runTask.IsCompleted)
            {
                _activeProcessingTask = null;
                _activeProcessingRunId = null;
                _activeProcessingCts = null;
            }
        }
    }

    private async Task ProcessDictationRunAsync(
        PendingDictation job,
        Guid? targetEnhanceId,
        Task<ActiveAppContext?>? pendingContextTask,
        Guid processingRunId,
        Task? previousTask,
        DateTimeOffset startClock,
        CancellationTokenSource runCts)
    {
        PendingDictation resolvedJob = job;

        try
        {
            if (targetEnhanceId is { } checkEnhanceId && !ContainsHistoryRecord(checkEnhanceId))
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

            bool shouldSkip = resolvedJob.Mode == OutputMode.Direct;
            bool needsGeminiForJob = resolvedJob.TranscriptionSource == TranscriptionSource.GeminiCloud
                || (targetEnhanceId is null && !shouldSkip && resolvedJob.FormatterSource == FormatterSource.Gemini);
            if (needsGeminiForJob && string.IsNullOrWhiteSpace(resolvedJob.ApiKey))
            {
                throw GeminiServiceException.MissingApiKey();
            }

            byte[] wavSnapshot = job.Capture.WavData.ToArray();
            double wavDuration = WavCodec.PcmDurationSeconds(wavSnapshot) ?? job.Capture.Duration;

            DateTimeOffset encodeStart = _timeProvider.GetUtcNow();
            EncodedAudio preparedAudio = resolvedJob.TranscriptionSource == TranscriptionSource.GeminiCloud
                ? await EncodeAudioAsync(wavSnapshot, runCts.Token).ConfigureAwait(false)
                : new EncodedAudio(wavSnapshot, AudioDefaults.WavMimeType);
            int encodeMs = ElapsedMs(encodeStart);

            DateTimeOffset contextStart = _timeProvider.GetUtcNow();
            if (pendingContextTask is not null)
            {
                ActiveAppContext? enriched = await pendingContextTask.ConfigureAwait(false);
                if (enriched is not null && !runCts.IsCancellationRequested)
                {
                    await _uiDispatcher.InvokeAsync(() =>
                    {
                        if (_currentVoiceSessionId is null && !_audioCapture.IsRecording && !_isStartingSession)
                        {
                            ActiveContext = enriched;
                        }
                    }, CancellationToken.None).ConfigureAwait(false);
                    resolvedJob = resolvedJob with { Context = enriched };
                }
            }

            runCts.Token.ThrowIfCancellationRequested();
            int contextMs = ElapsedMs(contextStart);

            ActiveAppContext currentContext = resolvedJob.Context;
            if (targetEnhanceId is { } enhanceId)
            {
                await RunEnhanceSessionBranchAsync(
                    targetId: enhanceId,
                    wavSnapshot: wavSnapshot,
                    preparedAudio: preparedAudio,
                    wavDuration: wavDuration,
                    captureDuration: job.Capture.Duration,
                    job: resolvedJob,
                    currentContext: currentContext,
                    processingRunId: processingRunId,
                    startClock: startClock,
                    cancellationToken: runCts.Token).ConfigureAwait(false);
                return;
            }

            OutputMode currentMode = resolvedJob.Mode;
            DateTimeOffset modelStart = _timeProvider.GetUtcNow();
            (SinglePassResult result, GeminiUsageMetadata? usage) = await ProcessDictationPipelineAsync(
                wavSnapshot: wavSnapshot,
                preparedAudio: preparedAudio,
                wavDuration: wavDuration,
                speechDurationSeconds: double.IsFinite(job.Capture.Duration) && job.Capture.Duration >= 0.0 ? job.Capture.Duration : null,
                transcriptionSource: resolvedJob.TranscriptionSource,
                formatterSource: resolvedJob.FormatterSource,
                localAsrModelId: resolvedJob.LocalAsrModelId,
                apiKey: resolvedJob.ApiKey,
                geminiModelId: resolvedJob.ModelId,
                mode: currentMode,
                customInstruction: resolvedJob.CustomInstruction,
                appContext: currentContext,
                dictionaryTerms: resolvedJob.DictionaryTerms,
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
                cancellationToken: runCts.Token).ConfigureAwait(false);

            runCts.Token.ThrowIfCancellationRequested();
            int modelMs = ElapsedMs(modelStart);
            int latencyMs = ElapsedMs(startClock);

            string output = OutputCleanup.SanitizeFinalOutput(
                raw: result.StructuredOutput,
                mode: currentMode,
                appContext: currentContext,
                customInstruction: resolvedJob.CustomInstruction,
                spokenOrSourceText: result.OriginalTranscript,
                dictionaryTerms: resolvedJob.DictionaryTerms);

            if (string.IsNullOrEmpty(output))
            {
                _soundCues.Abort();
                await _uiDispatcher.InvokeAsync(() =>
                {
                    SetLastFailedDictation(resolvedJob);
                    if (OwnsPill(processingRunId))
                    {
                        PillState = PillIndicatorState.Error("Nothing came back. Try again");
                        ReleaseProcessingOwnershipAndSchedulePillReset(
                            processingRunId,
                            TimeSpan.FromSeconds(EmptyOutputPillResetSeconds));
                    }
                }, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            int spokenWords = Math.Max(
                GeminiPricingEstimator.CountWords(result.OriginalTranscript),
                GeminiPricingEstimator.CountWords(output));
            (int promptTokens, int candidateTokens, int additionalInputTokens, double computedCostUsd) = ComputeAudioMetrics(
                usage,
                job.Capture.Duration,
                resolvedJob.CustomInstruction,
                output);
            bool usedCloudGemini = resolvedJob.TranscriptionSource == TranscriptionSource.GeminiCloud
                || (!shouldSkip && resolvedJob.FormatterSource == FormatterSource.Gemini);
            double costUsd = usedCloudGemini ? computedCostUsd : 0.0;
            string recordedModelId = resolvedJob.TranscriptionSource == TranscriptionSource.GeminiCloud
                ? resolvedJob.ModelId
                : resolvedJob.ActiveModelLabel;

            DictationRecord record = DictationRecord.Create(
                durationSeconds: job.Capture.Duration,
                activeMode: currentMode,
                modelId: recordedModelId,
                targetAppName: currentContext.AppName,
                originalTranscript: result.OriginalTranscript,
                structuredOutput: output,
                latencyMs: latencyMs,
                actionTag: result.ActionTag,
                targetBundleId: currentContext.BundleId,
                targetAppCategory: currentContext.EffectiveCategory,
                windowTitle: currentContext.WindowTitle,
                documentName: currentContext.DocumentName,
                promptTokens: promptTokens,
                candidateTokens: candidateTokens,
                estimatedCostUsd: costUsd,
                stageTimings: new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["encode"] = encodeMs,
                    ["context"] = contextMs,
                    ["model"] = modelMs,
                },
                timeProvider: _timeProvider);

            await _uiDispatcher.InvokeAsync(() =>
            {
                LastOutputText = output;
                PrependHistory(record);
                RecordUsageEvent(
                    audioDurationSeconds: job.Capture.Duration,
                    inputTokens: additionalInputTokens,
                    outputTokens: candidateTokens,
                    wordCount: spokenWords,
                    isPolished: !shouldSkip,
                    modelStt: recordedModelId,
                    modelRewriter: shouldSkip ? null : (resolvedJob.FormatterSource == FormatterSource.Gemini ? resolvedJob.ModelId : resolvedJob.FormatterSource.GetTitle()),
                    estimatedCostUsd: costUsd);
                SetLastFailedDictation(null);
                if (!HasDictatedOnce)
                {
                    HasDictatedOnce = true;
                }
            }, CancellationToken.None).ConfigureAwait(false);

            // Paste strictly in the order dictations were spoken.
            if (previousTask is not null)
            {
                await previousTask.WaitAsync(runCts.Token).ConfigureAwait(false);
            }

            runCts.Token.ThrowIfCancellationRequested();

            DateTimeOffset deliverStart = _timeProvider.GetUtcNow();
            if (resolvedJob.Target == DictationTarget.Studio)
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    InsertIntoStudioDraft(output);
                    int pasteMs = ElapsedMs(deliverStart);
                    int totalMs = ElapsedMs(startClock);
                    MergeStageTimings(record.Id, new Dictionary<string, int>(StringComparer.Ordinal)
                    {
                        ["paste"] = pasteMs,
                        ["total"] = totalMs,
                    });

                    if (OwnsPill(processingRunId))
                    {
                        string tag = (result.ActionTag ?? string.Empty).Trim();
                        string status = currentMode == OutputMode.SmartContextual && tag.Length > 0
                            ? SystemStrings.FormatAddedAsTag(tag)
                            : SystemStrings.AddedToStudio;
                        PillState = PillIndicatorState.Completed(status);
                        ReleaseProcessingOwnershipAndSchedulePillReset(
                            processingRunId,
                            TimeSpan.FromSeconds(StudioCompletedPillResetSeconds));
                    }
                }, CancellationToken.None).ConfigureAwait(false);

                EmitLog("dictation_completed", durationMs: ElapsedMs(startClock), wordCount: spokenWords);
                return;
            }

            string statusMessage = string.IsNullOrEmpty(result.DisplayStatus)
                ? currentMode.GetCompletedStatusText()
                : result.DisplayStatus;
            await DeliverOutputAsync(
                output: output,
                statusMessage: statusMessage,
                context: currentContext,
                mode: currentMode,
                actionTag: result.ActionTag,
                processingRunId: processingRunId,
                cancellationToken: runCts.Token).ConfigureAwait(false);

            runCts.Token.ThrowIfCancellationRequested();

            await _uiDispatcher.InvokeAsync(() =>
            {
                int pasteMs = ElapsedMs(deliverStart);
                int totalMs = ElapsedMs(startClock);
                MergeStageTimings(record.Id, new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["paste"] = pasteMs,
                    ["total"] = totalMs,
                });

                if (OwnsPill(processingRunId))
                {
                    ReleaseProcessingOwnershipAndSchedulePillReset(
                        processingRunId,
                        TimeSpan.FromSeconds(ExternalCompletedPillResetSeconds));
                }
            }, CancellationToken.None).ConfigureAwait(false);

            EmitLog("dictation_completed", durationMs: ElapsedMs(startClock), wordCount: spokenWords);
        }
        catch (OperationCanceledException) when (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested)
        {
            // Cancelled explicitly through the pill close button or app disposal.
        }
        catch (Exception ex)
        {
            if (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested)
            {
                return;
            }

            int? statusCode = (ex as GeminiServiceException)?.HttpStatusCode;
            EmitLog("dictation_failed", durationMs: ElapsedMs(startClock), statusCode: statusCode);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (targetEnhanceId is null)
                {
                    SetLastFailedDictation(resolvedJob);
                }

                if (OwnsPill(processingRunId))
                {
                    PillState = PillIndicatorState.Error(ex.Message);
                    double resetSeconds = CanRetryLastDictation
                        ? RetryableErrorPillResetSeconds
                        : NonRetryableErrorPillResetSeconds;
                    ReleaseProcessingOwnershipAndSchedulePillReset(
                        processingRunId,
                        TimeSpan.FromSeconds(resetSeconds));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            using (_processingLock.EnterScope())
            {
                if (_activeProcessingRunId == processingRunId)
                {
                    _activeProcessingRunId = null;
                    _activeProcessingTask = null;
                    _activeProcessingCts = null;
                }
            }

            if (targetEnhanceId is { } finishedEnhanceId)
            {
                try
                {
                    await _uiDispatcher.InvokeAsync(
                        () => ClearEnhanceTransformState(finishedEnhanceId, processingRunId),
                        CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    ClearEnhanceTransformState(finishedEnhanceId, processingRunId);
                }
            }

            using (_processingLock.EnterScope())
            {
                _inFlightProcessingRunIds.Remove(processingRunId);
                if (_inFlightProcessingRunIds.Count == 0)
                {
                    _allDictationsIdleTcs.TrySetResult();
                }
            }

            runCts.Dispose();
        }
    }

    private async Task<EncodedAudio> EncodeAudioAsync(byte[] wavSnapshot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EncodedAudio encoded = await Task.Run(() =>
        {
            try
            {
                EncodedAudio? result = _audioEncoder.Encode(wavSnapshot);
                if (result is not null
                    && !result.Bytes.IsEmpty
                    && !string.IsNullOrWhiteSpace(result.MimeType))
                {
                    return result;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Compressed encoding failure transparently falls back to WAV.
            }

            return new EncodedAudio(wavSnapshot, AudioDefaults.WavMimeType);
        }, cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        return encoded;
    }

    private void SetLastFailedDictation(PendingDictation? pending)
    {
        _lastFailedDictation = pending;
        CanRetryLastDictation = pending is not null;
    }

    // Windows: When the active context has an empty app name (or the macOS parity ActiveAppContext.Empty sentinel),
    // Windows sends "Windows" instead of macOS's "Mac".
    private static ActiveAppContext NormalizeContextForCompose(ActiveAppContext context) =>
        string.IsNullOrWhiteSpace(context.AppName) || context == ActiveAppContext.Empty
            ? context with { AppName = "Windows" }
            : context;

    private static (int PromptTokens, int CandidateTokens, int AdditionalInputTokens, double CostUsd) ComputeAudioMetrics(
        GeminiUsageMetadata? usage,
        double durationSeconds,
        string customInstruction,
        string outputText)
    {
        int audioToks = GeminiPricingEstimator.EstimateAudioTokens(durationSeconds);
        int promptTokens;
        int candidateTokens;
        if (usage is not null && usage.PromptTokenCount > 0)
        {
            promptTokens = usage.PromptTokenCount;
            candidateTokens = Math.Max(1, usage.BillableOutputTokenCount);
        }
        else
        {
            int promptInstructionTokens = string.IsNullOrEmpty(customInstruction)
                ? 120
                : GeminiPricingEstimator.EstimateTextTokens(customInstruction) + 120;
            promptTokens = audioToks + promptInstructionTokens;
            candidateTokens = Math.Max(1, GeminiPricingEstimator.EstimateTextTokens(outputText));
        }

        int additionalInputTokens = Math.Max(0, promptTokens - audioToks);
        double estCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: promptTokens,
            actualCandidateTokens: candidateTokens,
            audioDurationSeconds: durationSeconds,
            inputTokens: additionalInputTokens,
            outputTokens: candidateTokens);

        return (promptTokens, candidateTokens, additionalInputTokens, estCost);
    }

    private int ElapsedMs(DateTimeOffset start) =>
        Math.Max(0, (int)(_timeProvider.GetUtcNow() - start).TotalMilliseconds);
}
