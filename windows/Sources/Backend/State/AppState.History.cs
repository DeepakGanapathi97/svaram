using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double RetentionSweepIntervalSeconds = 60.0; // macOS: AppState+UsageAndSettings.startRetentionSweepTimer 60 * 1_000_000_000 ns

    private readonly Lock _retentionTimerLock = new();
    private ITimer? _retentionTimer;

    /// <summary>Prepends a dictation record, applies retention pruning and the 200-item cap, and saves asynchronously.</summary>
    // macOS: AppState+UsageAndSettings.prependHistory
    public void PrependHistory(DictationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (_disposed)
        {
            return;
        }

        History = _historyStore.Prepend(History, record, HistoryRetention);
        QueueSaveHistory();
    }

    /// <summary>Removes expired history entries under the current <see cref="HistoryRetention"/> window.</summary>
    // macOS: AppState+UsageAndSettings.purgeExpiredHistory
    public void PurgeExpiredHistory()
    {
        if (_disposed)
        {
            return;
        }

        IReadOnlyList<DictationRecord> pruned = _historyStore.PurgeExpired(History, HistoryRetention, out bool changed);
        if (!changed)
        {
            return;
        }

        History = pruned;
        RepairTranscriptSelectionAfterRemoval();
        QueueSaveHistory();
    }

    /// <summary>Cancels active rewrites, removes all transcript history without starter resurrection, and persists empty state.</summary>
    // macOS: AppState+UsageAndSettings.clearHistory
    public void ClearHistory()
    {
        if (_disposed)
        {
            return;
        }

        Guid[] activeIds;
        using (_transformLock.EnterScope())
        {
            activeIds = [.. _activeTransformCts.Keys, .. _transformingRecordIds];
        }

        for (int i = 0; i < activeIds.Length; i++)
        {
            CancelTransformTask(activeIds[i], keepIfEnhancing: false);
        }

        History = [];
        PendingDeleteRecordId = null;
        SelectedTranscriptRecordId = null;
        _settingsStore.SetHasSeededStarterHistory(true);
        QueueSaveHistory();
    }

    internal void StartRetentionSweepTimer()
    {
        TimeSpan interval = TimeSpan.FromSeconds(RetentionSweepIntervalSeconds);
        using (_retentionTimerLock.EnterScope())
        {
            if (_disposed)
            {
                return;
            }

            if (_retentionTimer is null)
            {
                _retentionTimer = _timeProvider.CreateTimer(
                    static state => ((AppState)state!).OnRetentionTimerElapsed(),
                    this,
                    interval,
                    interval);
            }
            else
            {
                _retentionTimer.Change(interval, interval);
            }
        }
    }

    private void DisposeRetentionSweepTimer()
    {
        ITimer? timer;
        using (_retentionTimerLock.EnterScope())
        {
            timer = _retentionTimer;
            _retentionTimer = null;
        }

        timer?.Dispose();
    }

    private void OnRetentionTimerElapsed()
    {
        if (_disposed)
        {
            return;
        }

        _uiDispatcher.Enqueue(() =>
        {
            if (!_disposed)
            {
                PurgeExpiredHistory();
            }
        });
    }

    private void RepairTranscriptSelectionAfterRemoval()
    {
        if (PendingDeleteRecordId is { } pendingId && !ContainsHistoryRecord(pendingId))
        {
            PendingDeleteRecordId = null;
        }

        if (SelectedTranscriptRecordId is { } selectedId && !ContainsHistoryRecord(selectedId))
        {
            IReadOnlyList<DictationRecord> filtered = FilteredHistory;
            SelectedTranscriptRecordId = filtered.Count > 0 ? filtered[0].Id : null;
        }
    }
}
