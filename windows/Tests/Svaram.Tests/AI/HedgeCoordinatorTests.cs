using System.Globalization;
using System.Net;
using Svaram.AI;
using Xunit;
using HedgeOutcome = Svaram.AI.HedgeCoordinator.HedgeOutcome<string>;
using HedgeWinner = Svaram.AI.HedgeCoordinator.HedgeWinner<string>;
using RequestProgress = Svaram.AI.HedgeCoordinator.RequestProgress;
using StallDeadlineExceededException = Svaram.AI.HedgeCoordinator.StallDeadlineExceededException;

namespace Svaram.Tests.AI;

/// <summary>Verifies HedgeCoordinator Task.WhenEach completion-order invariants independently of scheduler timing.</summary>
public sealed class HedgeCoordinatorTests
{
    private static CancellationTokenRegistration RegisterCancel<T>(
        TaskCompletionSource<T> tcs,
        CancellationToken token) =>
        token.Register(static state =>
        {
            (TaskCompletionSource<T> target, CancellationToken ct) = ((TaskCompletionSource<T>, CancellationToken))state!;
            target.TrySetCanceled(ct);
        }, (tcs, token));

    /// <summary>Verifies faulted backup yielded first while primary is already settled and succeeded never discards primary.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task BackupFaultYieldedFirstWhilePrimaryAlreadySettledReturnsPrimaryWinner(HttpStatusCode backupStatus)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bool stallLogged = false;

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration stallReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            () => stallLogged = true,
            ct);

        // Primary has already marked succeeded+settled BEFORE backup fault enters WhenEach first.
        backupProgress.MarkStarted();
        backupProgress.MarkSettled();
        primaryProgress.MarkSucceeded();

        backupTcs.SetException(ComposeServiceException.ApiError((int)backupStatus, "backup failed"));
        primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary answer", fromBackup: false));

        HedgeWinner winner = await raceTask;
        Assert.Equal("primary answer", winner.Response);
        Assert.False(winner.FromBackup);
        Assert.False(stallLogged);
    }

    /// <summary>Verifies faulted primary yielded first while backup is already settled and succeeded never discards backup.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task PrimaryFaultYieldedFirstWhileBackupAlreadySettledReturnsBackupWinner(
        HttpStatusCode primaryStatus,
        bool primaryHadFirstToken)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration stallReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            onStallCanceled: null,
            ct);

        primaryProgress.MarkStarted();
        if (primaryHadFirstToken)
        {
            primaryProgress.MarkFirstToken();
        }

        primaryProgress.MarkSettled();
        backupProgress.MarkStarted();
        backupProgress.MarkSucceeded();

        primaryTcs.SetException(ComposeServiceException.ApiError((int)primaryStatus, "primary failed"));
        backupTcs.SetResult(HedgeOutcome.FromAnswer("backup answer", fromBackup: true));

        HedgeWinner winner = await raceTask;
        Assert.Equal("backup answer", winner.Response);
        Assert.True(winner.FromBackup);
        Assert.Equal(primaryHadFirstToken, winner.PrimaryHadFirstToken);
    }

    /// <summary>Verifies stall deadline yielded first never overrides an already-succeeded primary or backup branch.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StallWatchdogYieldedFirstWhileBranchAlreadySucceededReturnsWinner(bool backupWon)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bool stallLogged = false;

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration primaryReg = RegisterCancel(primaryTcs, hedgeCts.Token);
        using CancellationTokenRegistration backupReg = RegisterCancel(backupTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            () => stallLogged = true,
            ct);

        primaryProgress.MarkStarted();
        backupProgress.MarkStarted();
        if (backupWon)
        {
            backupProgress.MarkSucceeded();
        }
        else
        {
            primaryProgress.MarkSucceeded();
        }

        stallTcs.SetException(new StallDeadlineExceededException());
        if (backupWon)
        {
            backupTcs.SetResult(HedgeOutcome.FromAnswer("backup beat stall", fromBackup: true));
        }
        else
        {
            primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary beat stall", fromBackup: false));
        }

        HedgeWinner winner = await raceTask;
        Assert.Equal(backupWon ? "backup beat stall" : "primary beat stall", winner.Response);
        Assert.Equal(backupWon, winner.FromBackup);
        Assert.False(stallLogged);
    }

    /// <summary>Verifies draining remaining completed tasks after stall deadline still recovers an answer completed right before cancellation.</summary>
    [Fact(Timeout = 5000)]
    public async Task StallWatchdogYieldedBeforeDrainRecoversValidAnswerCompletedBeforeCancel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bool stallLogged = false;

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration backupReg = RegisterCancel(backupTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            () => stallLogged = true,
            ct);

        primaryProgress.MarkStarted();
        backupProgress.MarkStarted();

        // Neither MarkSucceeded was called yet when stallTask enters WhenEach first.
        stallTcs.SetException(new StallDeadlineExceededException());
        primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary finished during drain", fromBackup: false));

        HedgeWinner winner = await raceTask;
        Assert.Equal("primary finished during drain", winner.Response);
        Assert.False(winner.FromBackup);
        Assert.False(stallLogged);
    }

    /// <summary>Verifies first completed valid answer wins when both branches succeed.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothBranchesSucceedingReturnsFirstDeliveredWinner(bool backupFirst)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration primaryReg = RegisterCancel(primaryTcs, hedgeCts.Token);
        using CancellationTokenRegistration backupReg = RegisterCancel(backupTcs, hedgeCts.Token);
        using CancellationTokenRegistration stallReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            onStallCanceled: null,
            ct);

        primaryProgress.MarkStarted();
        backupProgress.MarkStarted();

        if (backupFirst)
        {
            backupProgress.MarkSucceeded();
            backupTcs.SetResult(HedgeOutcome.FromAnswer("backup-first", fromBackup: true));
            primaryProgress.MarkSucceeded();
            primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary-second", fromBackup: false));
        }
        else
        {
            primaryProgress.MarkSucceeded();
            primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary-first", fromBackup: false));
            backupProgress.MarkSucceeded();
            backupTcs.SetResult(HedgeOutcome.FromAnswer("backup-second", fromBackup: true));
        }

        HedgeWinner winner = await raceTask;
        Assert.Equal(backupFirst ? "backup-first" : "primary-first", winner.Response);
        Assert.Equal(backupFirst, winner.FromBackup);
    }

    /// <summary>Verifies backup Skipped yielded before primary completion never hides primary success or primary failure.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BackupSkippedYieldedBeforePrimaryResolutionPreservesPrimaryOutcome(bool primarySucceeds)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration stallReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            onStallCanceled: null,
            ct);

        primaryProgress.MarkStarted();
        if (primarySucceeds)
        {
            primaryProgress.MarkSucceeded();
            backupTcs.SetResult(HedgeOutcome.Skipped);
            primaryTcs.SetResult(HedgeOutcome.FromAnswer("primary-ok", fromBackup: false));

            HedgeWinner winner = await raceTask;
            Assert.Equal("primary-ok", winner.Response);
        }
        else
        {
            primaryProgress.MarkSettled();
            backupTcs.SetResult(HedgeOutcome.Skipped);
            primaryTcs.SetException(ComposeServiceException.ApiError(503, "primary-503"));

            ComposeServiceException ex = await Assert.ThrowsAsync<ComposeServiceException>(() => raceTask);
            Assert.Equal(503, ex.HttpStatusCode);
        }
    }

    /// <summary>Verifies both branches failing yields the first error without cancelling while the other branch can still answer.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(true, 400, 503, 400)]
    [InlineData(false, 503, 400, 400)]
    [InlineData(true, 503, 400, 503)]
    [InlineData(false, 400, 503, 503)]
    public async Task BothBranchesFailingYieldsFirstCompletedErrorAfterBothSettle(
        bool primaryFirst,
        int primaryCode,
        int backupCode,
        int expectedCode)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration stallReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            onStallCanceled: null,
            ct);

        primaryProgress.MarkStarted();
        backupProgress.MarkStarted();

        if (primaryFirst)
        {
            primaryProgress.MarkSettled();
            primaryTcs.SetException(ComposeServiceException.ApiError(primaryCode, "primary"));
            backupProgress.MarkSettled();
            backupTcs.SetException(ComposeServiceException.ApiError(backupCode, "backup"));
        }
        else
        {
            backupProgress.MarkSettled();
            backupTcs.SetException(ComposeServiceException.ApiError(backupCode, "backup"));
            primaryProgress.MarkSettled();
            primaryTcs.SetException(ComposeServiceException.ApiError(primaryCode, "primary"));
        }

        ComposeServiceException ex = await Assert.ThrowsAsync<ComposeServiceException>(() => raceTask);
        Assert.Equal(expectedCode, ex.HttpStatusCode);
    }

    /// <summary>Verifies caller cancellation propagates OperationCanceledException cleanly.</summary>
    [Fact(Timeout = 5000)]
    public async Task CallerCancellationPropagatesOperationCanceledException()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        using CancellationTokenSource callerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(callerCts.Token);

        TaskCompletionSource<HedgeOutcome> primaryTcs = new();
        TaskCompletionSource<HedgeOutcome> backupTcs = new();
        TaskCompletionSource<HedgeOutcome> stallTcs = new();
        using CancellationTokenRegistration pReg = RegisterCancel(primaryTcs, hedgeCts.Token);
        using CancellationTokenRegistration bReg = RegisterCancel(backupTcs, hedgeCts.Token);
        using CancellationTokenRegistration sReg = RegisterCancel(stallTcs, hedgeCts.Token);

        Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
            primaryTcs.Task,
            backupTcs.Task,
            stallTcs.Task,
            primaryProgress,
            backupProgress,
            hedgeCts,
            TimeSpan.FromSeconds(8),
            onStallCanceled: null,
            callerCts.Token);

        callerCts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => raceTask);
    }

    /// <summary>Verifies stall timeout messages always format decimal durations using CultureInfo.InvariantCulture.</summary>
    [Fact(Timeout = 5000)]
    public async Task StallTimeoutMessageUsesInvariantCultureFormatting()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");

            RequestProgress primaryProgress = new();
            RequestProgress backupProgress = new();
            using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            TaskCompletionSource<HedgeOutcome> primaryTcs = new();
            TaskCompletionSource<HedgeOutcome> backupTcs = new();
            TaskCompletionSource<HedgeOutcome> stallTcs = new();
            using CancellationTokenRegistration pReg = RegisterCancel(primaryTcs, hedgeCts.Token);
            using CancellationTokenRegistration bReg = RegisterCancel(backupTcs, hedgeCts.Token);

            Task<HedgeWinner> raceTask = HedgeCoordinator.CoordinateTasksAsync(
                primaryTcs.Task,
                backupTcs.Task,
                stallTcs.Task,
                primaryProgress,
                backupProgress,
                hedgeCts,
                TimeSpan.FromSeconds(8.5),
                onStallCanceled: null,
                ct);

            primaryProgress.MarkStarted();
            backupProgress.MarkStarted();
            stallTcs.SetException(new StallDeadlineExceededException());

            ComposeServiceException ex = await Assert.ThrowsAsync<ComposeServiceException>(() => raceTask);
            Assert.Equal("Service error (408): Request stalled past 8.5s deadline.", ex.ConsumerMessage);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }
}
