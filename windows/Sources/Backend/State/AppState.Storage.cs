using Svaram.Models;
using Svaram.Stores;

namespace Svaram.State;

public sealed partial class AppState
{
    private const int StudioDraftDebounceMs = 400; // macOS: AppState+Studio.scheduleStudioDraftSave 400_000_000 ns

    /// <summary>Waits for all queued background history, usage, and Studio draft disk writes to finish.</summary>
    public async Task FlushStorageAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await FlushStudioDraftAsync(cancellationToken).ConfigureAwait(false);

        Task[] pending;
        using (_storageTaskLock.EnterScope())
        {
            pending = [.. _pendingStorageTasks];
        }

        if (pending.Length > 0)
        {
            await Task.WhenAll(pending).WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        await _settingsStore.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Prepends a dictation record, applies retention pruning and the 200-item cap, and saves asynchronously.</summary>
    public void PrependHistory(DictationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        History = _historyStore.Prepend(History, record, HistoryRetention);
        QueueSaveHistory();
    }

    /// <summary>Removes expired history entries under the current <see cref="HistoryRetention"/> window.</summary>
    public void PurgeExpiredHistory()
    {
        IReadOnlyList<DictationRecord> pruned = _historyStore.PurgeExpired(History, HistoryRetention, out bool changed);
        if (changed)
        {
            History = pruned;
            QueueSaveHistory();
        }
    }

    /// <summary>Appends a usage telemetry event capped at 1,000 items and persists asynchronously.</summary>
    public void RecordUsageEvent(
        double audioDurationSeconds,
        int inputTokens,
        int outputTokens,
        int wordCount = 0,
        bool isPolished = false,
        string modelStt = GeminiModelInfo.TranscriptionModelId,
        string? modelRewriter = null,
        double estimatedCostUsd = 0)
    {
        UsageEvent usageEvent = UsageEvent.Create(
            timeProvider: _timeProvider,
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            wordCount: wordCount,
            isPolished: isPolished,
            modelStt: modelStt,
            modelRewriter: modelRewriter,
            estimatedCostUsd: estimatedCostUsd);

        UsageHistory = UsageStore.Append(UsageHistory, usageEvent);
        QueueSaveUsageHistory();
    }

    /// <summary>Writes the current Studio draft to disk immediately.</summary>
    public async Task FlushStudioDraftAsync(CancellationToken cancellationToken = default)
    {
        CancelAndDispose(ref _studioDraftSaveCts);
        if (_disposed)
        {
            return;
        }

        string snapshot = StudioDraft;
        await _studioDraftSaveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_disposed)
            {
                await _studioDraftStore.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _studioDraftSaveGate.Release();
        }
    }

    private void ScheduleStudioDraftSave()
    {
        CancelAndDispose(ref _studioDraftSaveCts);
        if (_disposed)
        {
            return;
        }

        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        _studioDraftSaveCts = cts;
        TrackStorageTask(RunStudioDraftSaveAsync(cts));
    }

    private async Task RunStudioDraftSaveAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(StudioDraftDebounceMs), _timeProvider, cts.Token).ConfigureAwait(false);
            if (cts.IsCancellationRequested || _disposed)
            {
                return;
            }

            string snapshot = StudioDraft;
            await _studioDraftSaveGate.WaitAsync(cts.Token).ConfigureAwait(false);
            try
            {
                if (!cts.IsCancellationRequested && !_disposed)
                {
                    await _studioDraftStore.SaveAsync(snapshot, cts.Token).ConfigureAwait(false);
                }
            }
            finally
            {
                _studioDraftSaveGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            if (ReferenceEquals(_studioDraftSaveCts, cts))
            {
                _studioDraftSaveCts = null;
            }

            cts.Dispose();
        }
    }

    private void QueueSaveHistory()
    {
        if (_disposed)
        {
            return;
        }

        TrackStorageTask(SaveHistoryInternalAsync());
    }

    private async Task SaveHistoryInternalAsync()
    {
        try
        {
            await _historySaveGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                if (_disposed)
                {
                    return;
                }

                IReadOnlyList<DictationRecord> snapshot = History;
                await _historyStore.SaveAsync(snapshot, _disposeCts.Token).ConfigureAwait(false);
            }
            finally
            {
                _historySaveGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void QueueSaveUsageHistory()
    {
        if (_disposed)
        {
            return;
        }

        TrackStorageTask(SaveUsageInternalAsync());
    }

    private async Task SaveUsageInternalAsync()
    {
        try
        {
            await _usageSaveGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                if (_disposed)
                {
                    return;
                }

                IReadOnlyList<UsageEvent> snapshot = UsageHistory;
                await _usageStore.SaveAsync(snapshot, _disposeCts.Token).ConfigureAwait(false);
            }
            finally
            {
                _usageSaveGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void TrackStorageTask(Task task)
    {
        using (_storageTaskLock.EnterScope())
        {
            _pendingStorageTasks.Add(task);
        }

        _ = task.ContinueWith(
            (completed, state) =>
            {
                AppState self = (AppState)state!;
                using (self._storageTaskLock.EnterScope())
                {
                    self._pendingStorageTasks.Remove(completed);
                }
            },
            this,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void MergeStageTimings(Guid recordId, IReadOnlyDictionary<string, int> extra)
    {
        List<DictationRecord> updated = [.. History];
        int index = -1;
        for (int i = 0; i < updated.Count; i++)
        {
            if (updated[i].Id == recordId)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return;
        }

        Dictionary<string, int> merged = updated[index].StageTimings is { } existing
            ? new Dictionary<string, int>(existing, StringComparer.Ordinal)
            : new Dictionary<string, int>(StringComparer.Ordinal);
        foreach ((string key, int value) in extra)
        {
            merged[key] = value;
        }

        updated[index] = updated[index] with { StageTimings = merged.AsReadOnly() };
        History = updated.AsReadOnly();
        QueueSaveHistory();

        EmitLog(
            "dictation_stage_timings",
            durationMs: merged.TryGetValue("total", out int totalMs) ? totalMs : null,
            stageTimingsMs: merged.AsReadOnly());
    }

    internal bool ContainsHistoryRecord(Guid recordId) =>
        TryGetHistoryRecord(recordId, out _);

    internal bool TryGetHistoryRecord(Guid recordId, out DictationRecord? record)
    {
        IReadOnlyList<DictationRecord> list = History;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Id == recordId)
            {
                record = list[i];
                return true;
            }
        }

        record = null;
        return false;
    }

    internal void ReplaceHistoryRecord(Guid recordId, Func<DictationRecord, DictationRecord> updater)
    {
        List<DictationRecord> updated = [.. History];
        for (int i = 0; i < updated.Count; i++)
        {
            if (updated[i].Id == recordId)
            {
                updated[i] = updater(updated[i]);
                History = updated.AsReadOnly();
                return;
            }
        }
    }
}
