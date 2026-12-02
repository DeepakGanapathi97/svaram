using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies ContextSanitizer parity with macOS AccessibilityBridge sanitizers and edge cases.</summary>
public sealed class ContextSanitizerTests
{
    /// <summary>Ports the sanitizer assertions from Swift AccessibilityAndHotkeyTests.axSanitizationAndBrowserRouting.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.axSanitizationAndBrowserRouting")]
    public void ContextSanitizersMatchMacOSAssertions()
    {
        Assert.True(ContextSanitizer.IsSecureSubrole("AXSecureTextField", role: "AXTextField"));
        Assert.True(ContextSanitizer.IsSecureSubrole(null, role: "AXSecureTextField"));
        Assert.False(ContextSanitizer.IsSecureSubrole("AXSearchField", role: "AXTextField"));

        Assert.Equal("Main Window", ContextSanitizer.SanitizeWindowTitle("  Main\n\t  Window  "));
        string sanitizedLongTitle = ContextSanitizer.SanitizeWindowTitle(new string('x', 220));
        Assert.EndsWith("...", sanitizedLongTitle, StringComparison.Ordinal);
        Assert.True(sanitizedLongTitle.Length <= 183);

        Assert.Equal(
            "Services/SmartPromptBuilder.swift",
            ContextSanitizer.SanitizeDocumentName("file:///Users/dev/Projects/svaram/Services/SmartPromptBuilder.swift"));

        string sanitizedHttpsDoc = ContextSanitizer.SanitizeDocumentName("https://github.com/org/repo/pull/42?token=secret123#diff-1");
        Assert.Equal("pull/42", sanitizedHttpsDoc);
        Assert.DoesNotContain("secret123", sanitizedHttpsDoc, StringComparison.Ordinal);

        string cappedSel = ContextSanitizer.CapSelectedText(new string('a', 1400), maxChars: 1200);
        Assert.EndsWith("...[truncated]", cappedSel, StringComparison.Ordinal);

        string emojiBoundaryPrefix = new string('a', 199) + "👩‍🔬" + new string('c', 495);
        string balancedSource = emojiBoundaryPrefix + "CURSOR_ANCHOR" + "🚀" + new string('b', 700);
        int anchorUtf16Loc = emojiBoundaryPrefix.Length;
        string balancedSnippet = ContextSanitizer.ExtractBalancedSurroundingText(
            balancedSource,
            selectedLocationUtf16: anchorUtf16Loc,
            selectedLengthUtf16: 6);
        Assert.StartsWith("... ", balancedSnippet, StringComparison.Ordinal);
        Assert.EndsWith(" ...", balancedSnippet, StringComparison.Ordinal);
        Assert.Contains("CURSOR_ANCHOR🚀", balancedSnippet, StringComparison.Ordinal);
        Assert.DoesNotContain('\uFFFD', balancedSnippet);

        string tailFallback = ContextSanitizer.ExtractBalancedSurroundingText(balancedSource, selectedLocationUtf16: null);
        Assert.StartsWith("... ", tailFallback, StringComparison.Ordinal);
        Assert.EndsWith(new string('b', 100), tailFallback, StringComparison.Ordinal);
    }

    /// <summary>Verifies empty, null, huge, Unicode (Hindi, Telugu, emoji, combining marks), Windows path pinning, and budget cancellation cases.</summary>
    [Fact]
    public async Task SanitizersAndBudgetHandleUnicodeMaximumSizesWindowsPathsAndCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Secure field helper covers both Windows UIA IsPassword and macOS AX tokens.
        Assert.True(ContextSanitizer.IsSecureField(isPassword: true));
        Assert.True(ContextSanitizer.IsSecureField(isPassword: false, subrole: "AXSecureTextField", role: null));
        Assert.False(ContextSanitizer.IsSecureField(isPassword: false, subrole: "Edit", role: "Text"));

        // Empty / null / zero limits.
        Assert.Equal(string.Empty, ContextSanitizer.SanitizeWindowTitle(null));
        Assert.Equal(string.Empty, ContextSanitizer.SanitizeWindowTitle(" \t\r\n "));
        Assert.Equal("...", ContextSanitizer.SanitizeWindowTitle("Hello", maxLength: 0));
        Assert.Equal(string.Empty, ContextSanitizer.SanitizeDocumentName(null));
        Assert.Equal(string.Empty, ContextSanitizer.SanitizeDocumentName("  \n "));
        Assert.Equal(string.Empty, ContextSanitizer.CapSelectedText(null));
        Assert.Equal(string.Empty, ContextSanitizer.CapSelectedText("  \r\n "));
        Assert.Equal("\n...[truncated]", ContextSanitizer.CapSelectedText("Hello", maxChars: 0));
        Assert.Equal(string.Empty, ContextSanitizer.ExtractBalancedSurroundingText(null, 0));
        Assert.Equal(string.Empty, ContextSanitizer.ExtractBalancedSurroundingText(string.Empty, null));

        // Maximum size inputs + Unicode (Hindi, Telugu, emoji, combining marks).
        string unicodeMix = "नमस्ते తెలుగు e\u0301 👩‍🔬 🇮🇳 ";
        string huge = string.Concat(Enumerable.Repeat(unicodeMix, 2000));
        string hugeTitle = ContextSanitizer.SanitizeWindowTitle(huge);
        Assert.EndsWith("...", hugeTitle, StringComparison.Ordinal);
        string hugeSelected = ContextSanitizer.CapSelectedText(huge);
        Assert.EndsWith("\n...[truncated]", hugeSelected, StringComparison.Ordinal);
        string hugeSurrounding = ContextSanitizer.ExtractBalancedSurroundingText(huge, huge.Length / 2, 10);
        Assert.StartsWith("... ", hugeSurrounding, StringComparison.Ordinal);
        Assert.EndsWith(" ...", hugeSurrounding, StringComparison.Ordinal);

        // Windows drive, UNC, and file URL sanitization is covered in WindowsPathSanitizerTests.

        // Percent-encoded malformed escapes, trailing UTF-8 percent bytes, file schemes, IPv6, userinfo, and opaque schemes.
        Assert.Equal("bad%ZZname", ContextSanitizer.SanitizeDocumentName("https://example.com/bad%ZZname?token=1"));
        Assert.Equal("न", ContextSanitizer.SanitizeDocumentName("https://example.com/%E0%A4%A8"));
        Assert.Equal("Docs/Spec.md", ContextSanitizer.SanitizeDocumentName("file:Docs/Spec.md?x=1"));
        Assert.Equal(string.Empty, ContextSanitizer.SanitizeDocumentName("file://host"));
        Assert.Equal("[::1]", ContextSanitizer.SanitizeDocumentName("https://user@[::1]:8443"));
        Assert.Equal("example.com", ContextSanitizer.SanitizeDocumentName("https://user@example.com:8443"));
        Assert.Equal("[host:8080", ContextSanitizer.SanitizeDocumentName("https://[host:8080"));
        Assert.Equal("custom:", ContextSanitizer.SanitizeDocumentName("custom:"));

        // Surrounding text boundary conditions: location == totalLen with zero before radius, tail covering full text, Indic conjuncts across scripts.
        Assert.Equal("... ", ContextSanitizer.ExtractBalancedSurroundingText(new string('x', 50), 50, 0, 0, 5, 10));
        Assert.Equal(new string('x', 50), ContextSanitizer.ExtractBalancedSurroundingText(new string('x', 50), null, null, 30, 30, 20));
        Assert.Equal("क्ष\n...[truncated]", ContextSanitizer.CapSelectedText("क्षతతత", maxChars: 1));
        Assert.Equal("ক্ষ\n...[truncated]", ContextSanitizer.CapSelectedText("ক্ষককক", maxChars: 1));
        Assert.Equal("க்ஷ\n...[truncated]", ContextSanitizer.CapSelectedText("க்ஷகக", maxChars: 1));
        Assert.Equal("ಕ್ಷ\n...[truncated]", ContextSanitizer.CapSelectedText("ಕ್ಷಕಕ", maxChars: 1));
        Assert.Equal("ക്ഷ\n...[truncated]", ContextSanitizer.CapSelectedText("ക്ഷകക", maxChars: 1));
        Assert.Equal("क\u094D\u200Cष\n...[truncated]", ContextSanitizer.CapSelectedText("क\u094D\u200Cषक", maxChars: 1));
        Assert.Equal("क\u094D1\n...[truncated]", ContextSanitizer.CapSelectedText("क\u094D12", maxChars: 2));

        // Lone surrogate does not throw and does not crash surrounding-text windowing.
        string loneSurrogate = new string('x', 600) + "\uD800" + new string('y', 700);
        string loneResult = ContextSanitizer.ExtractBalancedSurroundingText(loneSurrogate, 600, 1);
        Assert.NotEmpty(loneResult);

        // Budget runner: returns baseline when budget elapses before enrichment completes, and honors cancellation.
        FakeTimeProvider fakeTime = new();
        ActiveAppContext baseline = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 42);
        ActiveAppContext enriched = baseline with { WindowTitle = "Notes.txt" };

        TaskCompletionSource<ActiveAppContext> slowTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<ActiveAppContext> timedOutTask = ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => slowTcs.Task,
            ContextSanitizer.DefaultCaptureBudget,
            fakeTime,
            ct);
        fakeTime.Advance(TimeSpan.FromMilliseconds(180));
        ActiveAppContext timedOut = await timedOutTask;
        Assert.Equal(baseline, timedOut);

        // Out-of-order late completion of slowTcs after timeout is ignored cleanly.
        slowTcs.SetResult(enriched);

        // Faulted enrichment falls back to baseline cleanly; null timeProvider uses system clock on immediate completion.
        ActiveAppContext faultedFallback = await ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => Task.FromException<ActiveAppContext>(new InvalidOperationException("UIA failed")),
            ContextSanitizer.DefaultCaptureBudget,
            null,
            ct);
        Assert.Equal(baseline, faultedFallback);

        // Fast completion wins before budget.
        ActiveAppContext fast = await ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => Task.FromResult(enriched),
            ContextSanitizer.DefaultCaptureBudget,
            fakeTime,
            ct);
        Assert.Equal(enriched, fast);

        // Minimum 50ms floor applied when budget < 50ms.
        TaskCompletionSource<ActiveAppContext> floorTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<ActiveAppContext> floorTask = ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => floorTcs.Task,
            TimeSpan.FromMilliseconds(10),
            fakeTime,
            ct);
        fakeTime.Advance(TimeSpan.FromMilliseconds(49));
        Assert.False(floorTask.IsCompleted);
        fakeTime.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(baseline, await floorTask);

        // Cancellation mid-operation throws OperationCanceledException.
        using CancellationTokenSource cts = new();
        TaskCompletionSource<ActiveAppContext> cancelTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<ActiveAppContext> cancelledTask = ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => cancelTcs.Task,
            ContextSanitizer.DefaultCaptureBudget,
            fakeTime,
            cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);
    }

    /// <summary>
    /// Verifies ExecuteWithBudgetAsync never blocks the caller when background work ignores cancellation,
    /// drops late results, keeps the worker CancellationToken valid until completion, and observes late faults.
    /// </summary>
    [Fact]
    public async Task ExecuteWithBudgetAsyncDropsLateResultsAndObservesLateFaultsWithoutBlocking()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider fakeTime = new();
        ActiveAppContext baseline = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 42);
        ActiveAppContext lateEnriched = baseline with { WindowTitle = "Late Secret Title" };

        string lateFaultMarker = $"LateUiaFailure-{Guid.NewGuid():N}";
        string cancelFaultMarker = $"CancelUiaFailure-{Guid.NewGuid():N}";
        List<Exception> matchingUnobserved = [];
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            foreach (Exception inner in e.Exception.Flatten().InnerExceptions)
            {
                if (inner.Message.Contains(lateFaultMarker, StringComparison.Ordinal)
                    || inner.Message.Contains(cancelFaultMarker, StringComparison.Ordinal))
                {
                    matchingUnobserved.Add(inner);
                    e.SetObserved();
                }
            }
        }

        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            // 1. Late success after budget expiry: caller returns immediately with baseline, late result is dropped,
            //    and the worker inspecting token.WaitHandle / linking a CTS after timeout does not hit ObjectDisposedException.
            TaskCompletionSource releaseLateSuccess = new(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource<bool> lateWorkerCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken capturedWorkerToken = default;

            Task<ActiveAppContext> timedOutTask = ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                async workerCt =>
                {
                    capturedWorkerToken = workerCt;
                    await releaseLateSuccess.Task.ConfigureAwait(false);
                    using CancellationTokenSource linkedAfterTimeout = CancellationTokenSource.CreateLinkedTokenSource(workerCt);
                    bool tokenValid = linkedAfterTimeout.IsCancellationRequested && workerCt.WaitHandle.WaitOne(0);
                    lateWorkerCompleted.SetResult(tokenValid);
                    return lateEnriched;
                },
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                ct);

            fakeTime.Advance(ContextSanitizer.DefaultCaptureBudget);
            ActiveAppContext timedOutResult = await timedOutTask;
            Assert.Equal(baseline, timedOutResult);
            Assert.True(capturedWorkerToken.IsCancellationRequested);

            releaseLateSuccess.SetResult();
            Assert.True(await lateWorkerCompleted.Task.WaitAsync(ct));

            // 2. Late fault after budget expiry is observed cleanly (no UnobservedTaskException).
            TaskCompletionSource releaseLateFault = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<ActiveAppContext>? capturedLateFaultTask = null;
            async Task<ActiveAppContext> LateFaultWorkerAsync()
            {
                await releaseLateFault.Task.ConfigureAwait(false);
                throw new InvalidOperationException(lateFaultMarker);
            }

            Task<ActiveAppContext> lateFaultCallerTask = ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ =>
                {
                    capturedLateFaultTask = LateFaultWorkerAsync();
                    return capturedLateFaultTask;
                },
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                ct);

            fakeTime.Advance(ContextSanitizer.DefaultCaptureBudget);
            Assert.Equal(baseline, await lateFaultCallerTask);
            releaseLateFault.SetResult();
            await Task.WhenAny(capturedLateFaultTask!).WaitAsync(ct);
            capturedLateFaultTask = null;

            // 3. Caller cancellation with a late-faulting uncooperative worker still throws OCE promptly and observes the fault.
            using CancellationTokenSource callerCts = new();
            TaskCompletionSource releaseCancelFault = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<ActiveAppContext>? capturedCancelFaultTask = null;
            async Task<ActiveAppContext> CancelFaultWorkerAsync()
            {
                await releaseCancelFault.Task.ConfigureAwait(false);
                throw new InvalidOperationException(cancelFaultMarker);
            }

            Task<ActiveAppContext> cancelFaultCallerTask = ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ =>
                {
                    capturedCancelFaultTask = CancelFaultWorkerAsync();
                    return capturedCancelFaultTask;
                },
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                callerCts.Token);

            await callerCts.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelFaultCallerTask);
            releaseCancelFault.SetResult();
            await Task.WhenAny(capturedCancelFaultTask!).WaitAsync(ct);
            capturedCancelFaultTask = null;

            // 4. Caller cancellation right as an already-completed task returns disposes CTS and throws OCE cleanly.
            using CancellationTokenSource alreadyDoneCancelCts = new();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ =>
                {
                    alreadyDoneCancelCts.Cancel();
                    return Task.FromResult(lateEnriched);
                },
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                alreadyDoneCancelCts.Token));

            // 5. Synchronous non-cancellation exception falls back to baseline; null return falls back to baseline.
            Assert.Equal(baseline, await ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ => throw new InvalidOperationException("Sync UIA failure"),
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                ct));
            Assert.Equal(baseline, await ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ => Task.FromResult<ActiveAppContext>(null!),
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                ct));

            // 6. Synchronous caller-cancellation exception rethrows OCE.
            using CancellationTokenSource syncCancelCts = new();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ContextSanitizer.ExecuteWithBudgetAsync(
                baseline,
                _ =>
                {
                    syncCancelCts.Cancel();
                    throw new OperationCanceledException(syncCancelCts.Token);
                },
                ContextSanitizer.DefaultCaptureBudget,
                fakeTime,
                syncCancelCts.Token));

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.Empty(matchingUnobserved);
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }
    }
}
