using System.Globalization;

namespace Svaram.AI;

/// <summary>Coordinates hedged primary/backup attempts and stall deadlines without discarding settled winners.</summary>
// macOS: GeminiService.hedged / RequestProgress / HedgeOutcome
internal static class HedgeCoordinator
{
    public static async Task<HedgeWinner<T>> ExecuteAsync<T>(
        Func<RequestProgress, CancellationToken, Task<T>> runPrimaryAsync,
        Func<RequestProgress, CancellationToken, Task<T>> runBackupAsync,
        HedgePolicy policy,
        int expectedOutputTokens,
        int uploadBytes,
        TimeProvider timeProvider,
        Action? onStallCanceled,
        CancellationToken operationToken)
    {
        ArgumentNullException.ThrowIfNull(runPrimaryAsync);
        ArgumentNullException.ThrowIfNull(runBackupAsync);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(timeProvider);

        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        TimeSpan deadline = policy.GetStallDeadline(uploadBytes);
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(operationToken);

        Task<HedgeOutcome<T>> primaryTask = RunPrimaryWrapperAsync();
        Task<HedgeOutcome<T>> backupTask = RunBackupWrapperAsync();
        Task<HedgeOutcome<T>> stallTask = RunStallWatchdogAsync();

        return await CoordinateTasksAsync(
            primaryTask,
            backupTask,
            stallTask,
            primaryProgress,
            backupProgress,
            hedgeCts,
            deadline,
            onStallCanceled,
            operationToken).ConfigureAwait(false);

        async Task<HedgeOutcome<T>> RunPrimaryWrapperAsync()
        {
            primaryProgress.MarkStarted();
            try
            {
                T res = await runPrimaryAsync(primaryProgress, hedgeCts.Token).ConfigureAwait(false);
                primaryProgress.MarkSucceeded();
                return HedgeOutcome<T>.FromAnswer(res, fromBackup: false);
            }
            finally
            {
                primaryProgress.MarkSettled();
            }
        }

        async Task<HedgeOutcome<T>> RunBackupWrapperAsync()
        {
            if (policy.FirstTokenDelaySeconds > 0.0)
            {
                await Task.Delay(TimeSpan.FromSeconds(policy.FirstTokenDelaySeconds), timeProvider, hedgeCts.Token).ConfigureAwait(false);
            }

            if (primaryProgress.IsSettled)
            {
                return HedgeOutcome<T>.Skipped;
            }

            if (policy.FirstTokenDelaySeconds > 0.0 && primaryProgress.HasFirstToken)
            {
                double expectedDecode = Math.Max(1, expectedOutputTokens) / Math.Max(1.0, policy.OutputTokensPerSecond);
                double remaining = expectedDecode + policy.CompletionGraceSeconds - policy.FirstTokenDelaySeconds;
                if (remaining > 0.0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(remaining), timeProvider, hedgeCts.Token).ConfigureAwait(false);
                }

                if (primaryProgress.IsSettled)
                {
                    return HedgeOutcome<T>.Skipped;
                }
            }

            if (primaryProgress.IsSettled || hedgeCts.IsCancellationRequested)
            {
                return HedgeOutcome<T>.Skipped;
            }

            backupProgress.MarkStarted();
            try
            {
                if (primaryProgress.IsSettled || hedgeCts.IsCancellationRequested)
                {
                    return HedgeOutcome<T>.Skipped;
                }

                T res = await runBackupAsync(backupProgress, hedgeCts.Token).ConfigureAwait(false);
                backupProgress.MarkSucceeded();
                return HedgeOutcome<T>.FromAnswer(res, fromBackup: true);
            }
            finally
            {
                backupProgress.MarkSettled();
            }
        }

        async Task<HedgeOutcome<T>> RunStallWatchdogAsync()
        {
            await Task.Delay(deadline, timeProvider, hedgeCts.Token).ConfigureAwait(false);
            if (primaryProgress.IsSettled
                || backupProgress.HasSucceeded
                || primaryProgress.HasFirstToken
                || backupProgress.HasFirstToken)
            {
                return HedgeOutcome<T>.Skipped;
            }

            throw new StallDeadlineExceededException();
        }
    }

    internal static async Task<HedgeWinner<T>> CoordinateTasksAsync<T>(
        Task<HedgeOutcome<T>> primaryTask,
        Task<HedgeOutcome<T>> backupTask,
        Task<HedgeOutcome<T>> stallTask,
        RequestProgress primaryProgress,
        RequestProgress backupProgress,
        CancellationTokenSource hedgeCts,
        TimeSpan deadline,
        Action? onStallCanceled,
        CancellationToken operationToken)
    {
        HedgeOutcome<T>? winner = null;
        Exception? firstError = null;
        bool stallExceeded = false;
        bool cancelingAndDraining = false;

        try
        {
            await foreach (Task<HedgeOutcome<T>> completed in Task.WhenEach(primaryTask, backupTask, stallTask).ConfigureAwait(false))
            {
                if (completed.IsCanceled)
                {
                    continue;
                }

                if (completed.IsFaulted)
                {
                    Exception failure = completed.Exception!.InnerException ?? completed.Exception;
                    if (failure is StallDeadlineExceededException)
                    {
                        if (!RequestProgress.AnySucceeded(primaryProgress, backupProgress))
                        {
                            stallExceeded = true;
                            if (!cancelingAndDraining)
                            {
                                cancelingAndDraining = true;
                                await hedgeCts.CancelAsync().ConfigureAwait(false);
                            }
                        }

                        continue;
                    }

                    if (failure is OperationCanceledException && hedgeCts.IsCancellationRequested && !operationToken.IsCancellationRequested)
                    {
                        continue;
                    }

                    firstError ??= failure;
                }
                else
                {
                    HedgeOutcome<T> outcome = await completed.ConfigureAwait(false);
                    if (outcome.HasAnswer && outcome.Response is not null)
                    {
                        winner ??= outcome;
                        if (!cancelingAndDraining)
                        {
                            cancelingAndDraining = true;
                            await hedgeCts.CancelAsync().ConfigureAwait(false);
                        }

                        break;
                    }
                }

                // Nothing left that can answer (and neither branch has already succeeded): cancel timers and drain remaining tasks.
                if (!cancelingAndDraining
                    && !primaryProgress.CanPrimaryStillAnswer
                    && !backupProgress.CanBackupStillAnswer
                    && firstError is not null)
                {
                    cancelingAndDraining = true;
                    await hedgeCts.CancelAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            await hedgeCts.CancelAsync().ConfigureAwait(false);
            await AwaitAllQuietlyAsync(primaryTask, backupTask, stallTask).ConfigureAwait(false);
        }

        winner ??= await TryExtractCompletedWinnerAsync(primaryTask).ConfigureAwait(false)
            ?? await TryExtractCompletedWinnerAsync(backupTask).ConfigureAwait(false);
        if (winner is { HasAnswer: true, Response: not null } winningOutcome)
        {
            return new HedgeWinner<T>(winningOutcome.Response, winningOutcome.FromBackup, primaryProgress.HasFirstToken);
        }

        operationToken.ThrowIfCancellationRequested();

        if (stallExceeded)
        {
            onStallCanceled?.Invoke();
            throw ComposeServiceException.Timeout(
                string.Create(CultureInfo.InvariantCulture, $"Request stalled past {deadline.TotalSeconds:0.0}s deadline."));
        }

        throw firstError ?? new OperationCanceledException(operationToken);
    }

    private static async Task<HedgeOutcome<T>?> TryExtractCompletedWinnerAsync<T>(Task<HedgeOutcome<T>> task)
    {
        if (task.IsCompletedSuccessfully)
        {
            HedgeOutcome<T> outcome = await task.ConfigureAwait(false);
            if (outcome.HasAnswer && outcome.Response is not null)
            {
                return outcome;
            }
        }

        return null;
    }

    private static async Task AwaitAllQuietlyAsync(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch
        {
            // Loser cancellations and fallback errors are handled by the caller.
        }
    }

    internal sealed class RequestProgress
    {
        private readonly Lock _gate = new();
        private bool _firstToken;
        private bool _started;
        private bool _succeeded;
        private bool _settled;

        public bool HasFirstToken
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _firstToken;
                }
            }
        }

        public bool HasStarted
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _started;
                }
            }
        }

        public bool IsSettled
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _settled;
                }
            }
        }

        public bool HasSucceeded
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _succeeded;
                }
            }
        }

        public bool CanPrimaryStillAnswer
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _succeeded || !_settled;
                }
            }
        }

        public bool CanBackupStillAnswer
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return _succeeded || (_started && !_settled);
                }
            }
        }

        public void MarkFirstToken()
        {
            using (_gate.EnterScope())
            {
                _firstToken = true;
            }
        }

        public void MarkStarted()
        {
            using (_gate.EnterScope())
            {
                _started = true;
            }
        }

        public void MarkSucceeded()
        {
            using (_gate.EnterScope())
            {
                _succeeded = true;
                _settled = true;
            }
        }

        public void MarkSettled()
        {
            using (_gate.EnterScope())
            {
                _settled = true;
            }
        }

        public static bool AnySucceeded(RequestProgress primary, RequestProgress backup) =>
            primary.HasSucceeded || backup.HasSucceeded;
    }

    internal sealed class StallDeadlineExceededException : Exception
    {
    }

    internal readonly record struct HedgeOutcome<T>(bool HasAnswer, T? Response, bool FromBackup)
    {
        public static HedgeOutcome<T> Skipped => new(false, default, false);

        public static HedgeOutcome<T> FromAnswer(T response, bool fromBackup) =>
            new(true, response, fromBackup);
    }

    internal readonly record struct HedgeWinner<T>(T Response, bool FromBackup, bool PrimaryHadFirstToken);
}
