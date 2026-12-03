using System.Collections.ObjectModel;
using Svaram.AI;
using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double CopiedRecordResetSeconds = 1.5; // macOS: AppState+Transforms.copyText 1_500_000_000 ns
    private const double TransformErrorPillResetSeconds = 3.5; // macOS: AppState+Transforms.selectOrGenerateVariant schedulePillReset(after: 3.5)

    /// <summary>Returns whether the specified history record is currently rewriting or enhancing.</summary>
    // macOS: AppState+Transforms.isTransformingRecord
    public bool IsTransformingRecord(Guid recordId)
    {
        using (_transformLock.EnterScope())
        {
            return _transformingRecordIds.Contains(recordId) || _transformingRecordId == recordId;
        }
    }

    /// <summary>Toggles between displaying the original transcript and the active formatted variant for a record.</summary>
    // macOS: AppState+Transforms.toggleShowOriginal
    public void ToggleShowOriginal(Guid recordId)
    {
        if (_disposed || !ContainsHistoryRecord(recordId))
        {
            return;
        }

        ReplaceHistoryRecord(recordId, record => record with { IsShowingOriginal = !record.IsShowingOriginal });
        QueueSaveHistory();
    }

    /// <summary>Switches a history record to <paramref name="mode"/>, generating and caching the variant when absent.</summary>
    // macOS: AppState+Transforms.selectOrGenerateVariant
    public void SelectOrGenerateVariant(Guid recordId, OutputMode mode) =>
        _ = SelectOrGenerateVariantInternalAsync(recordId, mode, observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Asynchronously switches a history record to <paramref name="mode"/>, generating and caching the variant when absent.</summary>
    public Task SelectOrGenerateVariantAsync(Guid recordId, OutputMode mode, CancellationToken cancellationToken = default) =>
        SelectOrGenerateVariantInternalAsync(recordId, mode, observeCallerCancellation: true, cancellationToken);

    /// <summary>Copies the record's currently displayed text to the clipboard and activates the copied indicator.</summary>
    // macOS: AppState+Transforms.copyRecord
    public void CopyRecord(DictationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (_disposed)
        {
            return;
        }

        _ = CopyTextInternalAsync(record.DisplayedText, record.Id, observeCallerCancellation: false, CancellationToken.None);
    }

    /// <summary>Asynchronously copies the record's currently displayed text to the clipboard and activates the copied indicator.</summary>
    public Task CopyRecordAsync(DictationRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return CopyTextInternalAsync(record.DisplayedText, record.Id, observeCallerCancellation: true, cancellationToken);
    }

    /// <summary>Deletes a history record, cancels any active transform on it, prevents starter resurrection, and repairs selection.</summary>
    // macOS: AppState+Transforms.deleteHistoryRecord
    public void DeleteHistoryRecord(Guid recordId)
    {
        if (_disposed)
        {
            return;
        }

        CancelTransformTask(recordId, keepIfEnhancing: false);

        List<DictationRecord> updated = new(History.Count);
        bool removed = false;
        for (int i = 0; i < History.Count; i++)
        {
            DictationRecord item = History[i];
            if (item.Id == recordId)
            {
                removed = true;
                continue;
            }

            updated.Add(item);
        }

        if (removed)
        {
            History = updated.AsReadOnly();
        }

        _settingsStore.SetHasSeededStarterHistory(true);
        QueueSaveHistory();

        if (PendingDeleteRecordId == recordId)
        {
            PendingDeleteRecordId = null;
        }

        if (SelectedTranscriptRecordId == recordId
            || (SelectedTranscriptRecordId is { } selectedId && !ContainsHistoryRecord(selectedId)))
        {
            IReadOnlyList<DictationRecord> filtered = FilteredHistory;
            SelectedTranscriptRecordId = filtered.Count > 0 ? filtered[0].Id : null;
        }
    }

    internal void CancelTransformTask(Guid recordId, bool keepIfEnhancing = true)
    {
        CancellationTokenSource? oldCts = null;
        bool idsChanged = false;
        bool primaryChanged = false;

        using (_transformLock.EnterScope())
        {
            if (_activeTransformCts.Remove(recordId, out CancellationTokenSource? foundCts))
            {
                oldCts = foundCts;
            }

            _activeTransformTokens.Remove(recordId);
            bool keepForEnhance = keepIfEnhancing && _activeEnhanceTargetId == recordId;
            if (!keepForEnhance)
            {
                if (_activeEnhanceTargetId == recordId)
                {
                    _activeEnhanceTargetId = null;
                    _activeEnhanceRunId = null;
                }

                if (_transformingRecordIds.Remove(recordId))
                {
                    _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>(_transformingRecordIds));
                    idsChanged = true;
                }

                Guid? nextPrimary = _transformingRecordId == recordId
                    ? GetFirstTransformingRecordIdLocked()
                    : _transformingRecordId;
                if (_transformingRecordId != nextPrimary)
                {
                    _transformingRecordId = nextPrimary;
                    primaryChanged = true;
                }
            }
        }

        CancelAndDispose(ref oldCts);
        NotifyTransformPropertiesChanged(idsChanged, primaryChanged);
    }

    internal async Task<(string RawText, string? ActionTag, GeminiUsageMetadata? Usage)> ExecuteTextTransformAsync(
        string sourceText,
        OutputMode mode,
        ActiveAppContext composeContext,
        string customInstruction,
        IReadOnlyList<string> dictionaryTerms,
        CancellationToken cancellationToken)
    {
        (string formattedText, string actionTag, GeminiUsageMetadata? usage) = await FormatTextUsingSourceAsync(
            sourceText: sourceText,
            formatter: EffectiveFormatterSource,
            mode: mode,
            customSystemInstruction: customInstruction,
            appContext: composeContext,
            dictionaryTerms: dictionaryTerms,
            apiKeyOverride: _apiKey,
            geminiModelIdOverride: EffectiveModelId,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        string? normalizedTag = string.IsNullOrEmpty(actionTag) ? null : actionTag;
        return (formattedText, normalizedTag, usage);
    }

    internal void NotifyTransformPropertiesChanged(bool idsChanged, bool primaryChanged)
    {
        if (idsChanged)
        {
            OnPropertyChanged(nameof(TransformingRecordIds));
        }

        if (primaryChanged)
        {
            OnPropertyChanged(nameof(TransformingRecordId));
        }
    }

    private async Task SelectOrGenerateVariantInternalAsync(
        Guid recordId,
        OutputMode mode,
        bool observeCallerCancellation,
        CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetHistoryRecord(recordId, out DictationRecord? record) || record is null)
        {
            return;
        }

        using (_transformLock.EnterScope())
        {
            if (_activeEnhanceTargetId == recordId)
            {
                return;
            }
        }

        if (mode == OutputMode.Direct)
        {
            CancelTransformTask(recordId);
            ReplaceHistoryRecord(recordId, r => r.WithVariant(OutputMode.Direct, r.OriginalTranscript) with
            {
                IsShowingOriginal = false,
                ActiveMode = OutputMode.Direct,
            });
            QueueSaveHistory();
            await CopyTextInternalAsync(record.OriginalTranscript, recordId, observeCallerCancellation, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (record.Variants.TryGetValue(mode.ToRawValue(), out string? existing) && !string.IsNullOrEmpty(existing))
        {
            CancelTransformTask(recordId);
            ReplaceHistoryRecord(recordId, r => r with
            {
                IsShowingOriginal = false,
                ActiveMode = mode,
            });
            QueueSaveHistory();
            await CopyTextInternalAsync(existing, recordId, observeCallerCancellation, cancellationToken).ConfigureAwait(false);
            return;
        }

        CancelTransformTask(recordId);

        Guid runToken = Guid.NewGuid();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        bool idsChanged = false;
        bool primaryChanged = false;

        using (_transformLock.EnterScope())
        {
            if (_disposed || _activeEnhanceTargetId == recordId)
            {
                runCts.Dispose();
                return;
            }

            _activeTransformTokens[recordId] = runToken;
            _activeTransformCts[recordId] = runCts;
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

        string source = record.OriginalTranscript;
        ActiveAppContext recordContext = record.TargetAppContext;
        ActiveAppContext composeContext = NormalizeContextForCompose(recordContext);
        string customInstruction = Instruction(mode);
        IReadOnlyList<string> terms = DictionaryTerms;
        DateTimeOffset startClock = _timeProvider.GetUtcNow();

        try
        {
            (string rawTransformed, string? updatedActionTag, _) = await ExecuteTextTransformAsync(
                sourceText: source,
                mode: mode,
                composeContext: composeContext,
                customInstruction: customInstruction,
                dictionaryTerms: terms,
                cancellationToken: runCts.Token).ConfigureAwait(false);

            if (runCts.IsCancellationRequested || !IsCurrentTransformToken(recordId, runToken))
            {
                if (observeCallerCancellation && cancellationToken.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return;
            }

            string transformed = OutputCleanup.SanitizeFinalOutput(
                raw: rawTransformed,
                mode: mode,
                appContext: recordContext,
                customInstruction: customInstruction,
                spokenOrSourceText: source,
                dictionaryTerms: terms);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed
                    || runCts.IsCancellationRequested
                    || !IsCurrentTransformToken(recordId, runToken)
                    || string.IsNullOrEmpty(transformed)
                    || !ContainsHistoryRecord(recordId))
                {
                    return;
                }

                ReplaceHistoryRecord(recordId, current => current.WithVariant(mode, transformed) with
                {
                    ActiveMode = mode,
                    ActionTag = updatedActionTag ?? current.ActionTag,
                    IsShowingOriginal = false,
                });
                QueueSaveHistory();
                _ = CopyTextInternalAsync(transformed, recordId, observeCallerCancellation: false, CancellationToken.None);

                int inToks = GeminiPricingEstimator.EstimateTextTokens(source) + 120;
                int outToks = GeminiPricingEstimator.EstimateTextTokens(transformed) + 64;
                double estCost = GeminiPricingEstimator.CalculateCost(
                    audioDurationSeconds: 0,
                    inputTokens: inToks,
                    outputTokens: outToks);
                RecordUsageEvent(
                    audioDurationSeconds: 0,
                    inputTokens: inToks,
                    outputTokens: outToks,
                    wordCount: GeminiPricingEstimator.CountWords(transformed),
                    isPolished: true,
                    modelStt: GeminiModelInfo.TranscriptionModelId,
                    modelRewriter: GeminiModelInfo.RewritingModelId,
                    estimatedCostUsd: estCost);
            }, CancellationToken.None).ConfigureAwait(false);

            EmitLog("variant_transform_completed", durationMs: ElapsedMs(startClock), wordCount: GeminiPricingEstimator.CountWords(transformed));
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer variant selection, delete, enhance, or disposal.
        }
        catch (Exception ex)
        {
            if (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested || !IsCurrentTransformToken(recordId, runToken))
            {
                return;
            }

            int? statusCode = (ex as GeminiServiceException)?.HttpStatusCode;
            EmitLog("variant_transform_failed", durationMs: ElapsedMs(startClock), statusCode: statusCode);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested || !IsCurrentTransformToken(recordId, runToken))
                {
                    return;
                }

                PillState = PillIndicatorState.Error(ex.Message);
                SchedulePillReset(TimeSpan.FromSeconds(TransformErrorPillResetSeconds));
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            await FinalizeVariantTransformRunAsync(recordId, runToken, runCts).ConfigureAwait(false);
        }
    }

    private async Task FinalizeVariantTransformRunAsync(Guid recordId, Guid runToken, CancellationTokenSource runCts)
    {
        bool finallyIdsChanged = false;
        bool finallyPrimaryChanged = false;
        bool shouldNotify = false;

        using (_transformLock.EnterScope())
        {
            if (_activeTransformTokens.TryGetValue(recordId, out Guid activeToken) && activeToken == runToken)
            {
                _activeTransformTokens.Remove(recordId);
                if (_activeTransformCts.TryGetValue(recordId, out CancellationTokenSource? storedCts)
                    && ReferenceEquals(storedCts, runCts))
                {
                    _activeTransformCts.Remove(recordId);
                }

                if (_activeEnhanceTargetId != recordId && _transformingRecordIds.Remove(recordId))
                {
                    _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>(_transformingRecordIds));
                    finallyIdsChanged = true;
                }

                if (_transformingRecordId == recordId && _activeEnhanceTargetId != recordId)
                {
                    Guid? nextPrimary = GetFirstTransformingRecordIdLocked();
                    if (_transformingRecordId != nextPrimary)
                    {
                        _transformingRecordId = nextPrimary;
                        finallyPrimaryChanged = true;
                    }
                }

                shouldNotify = finallyIdsChanged || finallyPrimaryChanged;
            }
        }

        runCts.Dispose();
        if (shouldNotify)
        {
            await InvokeNotifyTransformPropertiesChangedAsync(finallyIdsChanged, finallyPrimaryChanged).ConfigureAwait(false);
        }
    }

    private async Task CopyTextInternalAsync(
        string text,
        Guid recordId,
        bool observeCallerCancellation,
        CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        try
        {
            Task<uint> writeTask = _clipboard.SetTextAsync(text, excludeFromHistory: true, linkedCts.Token);
            ScheduleCopiedRecordReset(recordId);
            _ = await writeTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
        }
    }

    private void CancelCopiedRecordReset()
    {
        CancellationTokenSource? previous;
        using (_transformLock.EnterScope())
        {
            previous = _copiedResetCts;
            _copiedResetCts = null;
            _copiedResetTask = null;
        }

        CancelSafe(previous);
    }

    private void ScheduleCopiedRecordReset(Guid recordId)
    {
        CancellationTokenSource? previous;
        CancellationTokenSource next = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        CancellationToken token = next.Token;

        using (_transformLock.EnterScope())
        {
            if (_disposed)
            {
                next.Dispose();
                return;
            }

            previous = _copiedResetCts;
            _copiedResetCts = next;
            _copiedResetTask = null;
            _copiedRecordId = recordId;
        }

        CancelSafe(previous);
        OnPropertyChanged(nameof(CopiedRecordId));
        Task resetTask = RunCopiedRecordResetTimerAsync(recordId, next, token);
        using (_transformLock.EnterScope())
        {
            if (ReferenceEquals(_copiedResetCts, next))
            {
                _copiedResetTask = resetTask;
            }
        }
    }

    private async Task RunCopiedRecordResetTimerAsync(Guid recordId, CancellationTokenSource cts, CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(CopiedRecordResetSeconds), _timeProvider, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                bool cleared = false;
                using (_transformLock.EnterScope())
                {
                    if (!token.IsCancellationRequested && ReferenceEquals(_copiedResetCts, cts) && _copiedRecordId == recordId)
                    {
                        _copiedRecordId = null;
                        _copiedResetCts = null;
                        _copiedResetTask = null;
                        cleared = true;
                    }
                }

                if (cleared)
                {
                    OnPropertyChanged(nameof(CopiedRecordId));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            using (_transformLock.EnterScope())
            {
                if (ReferenceEquals(_copiedResetCts, cts))
                {
                    _copiedResetCts = null;
                    _copiedResetTask = null;
                }
            }

            cts.Dispose();
        }
    }

    private bool IsCurrentTransformToken(Guid recordId, Guid runToken)
    {
        using (_transformLock.EnterScope())
        {
            return _activeTransformTokens.TryGetValue(recordId, out Guid active) && active == runToken;
        }
    }

    private Guid? GetFirstTransformingRecordIdLocked()
    {
        foreach (Guid id in _transformingRecordIds)
        {
            return id;
        }

        return null;
    }

    private Task InvokeNotifyTransformPropertiesChangedAsync(bool idsChanged, bool primaryChanged)
    {
        if (_disposed)
        {
            NotifyTransformPropertiesChanged(idsChanged, primaryChanged);
            return Task.CompletedTask;
        }

        return _uiDispatcher.InvokeAsync(
            () => NotifyTransformPropertiesChanged(idsChanged, primaryChanged),
            CancellationToken.None);
    }

    private void CancelAllTransformTasksOnDispose()
    {
        List<CancellationTokenSource> toCancel = [];
        using (_transformLock.EnterScope())
        {
            foreach (CancellationTokenSource cts in _activeTransformCts.Values)
            {
                toCancel.Add(cts);
            }

            _activeTransformCts.Clear();
            _activeTransformTokens.Clear();
            _transformingRecordIds.Clear();
            _transformingRecordIdsSnapshot = new ReadOnlySet<Guid>(new HashSet<Guid>());
            _transformingRecordId = null;
            _activeEnhanceTargetId = null;
            _activeEnhanceRunId = null;
            _isQuickTransforming = false;
            _copiedRecordId = null;
            _studioDraftCopied = false;
        }

        for (int i = 0; i < toCancel.Count; i++)
        {
            CancellationTokenSource? cts = toCancel[i];
            CancelAndDispose(ref cts);
        }
    }
}
