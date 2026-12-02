using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies UiaContextReader baseline, UIA enrichment, UWP resolution, budget, and safety guarantees using fakes.</summary>
public sealed class UiaContextReaderTests
{
    /// <summary>Verifies baseline capture resolves PID, lowercase exe BundleId, FileDescription AppName, fallback exe name, sanitized title, and category.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge+Context.captureContext")]
    public void CaptureBaselineResolvesProcessImagePathBundleIdFileDescriptionFallbackTitleAndCategory()
    {
        FakeProcessInspector processInspector = new(currentProcessId: 999);
        FakeUiAutomationBackend uiaBackend = new();
        FakeTimeProvider timeProvider = new();
        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider);

        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(101),
            ProcessId: 2001,
            ImagePath: @"C:\Windows\System32\Notepad.exe",
            ExecutableName: "Notepad.exe",
            FileDescription: "  Windows Notepad  ",
            WindowTitle: "  Draft\t\nNotes  ");

        ActiveAppContext notepadContext = reader.CaptureBaseline();
        Assert.Equal("Windows Notepad", notepadContext.AppName);
        Assert.Equal("notepad.exe", notepadContext.BundleId);
        Assert.Equal("Notes / Docs", notepadContext.Category);
        Assert.Equal("Draft Notes", notepadContext.WindowTitle);
        Assert.Equal(2001, notepadContext.ProcessIdentifier);
        Assert.Equal(0, uiaBackend.InitializeCount);

        // Fallback to executable name when FileDescription is empty or whitespace.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(102),
            ProcessId: 2002,
            ImagePath: @"C:\Tools\CustomTool.exe",
            ExecutableName: "CustomTool.exe",
            FileDescription: "   ",
            WindowTitle: "Workspace");

        ActiveAppContext fallbackContext = reader.CaptureBaseline();
        Assert.Equal("CustomTool.exe", fallbackContext.AppName);
        Assert.Equal("customtool.exe", fallbackContext.BundleId);
        Assert.Equal("General", fallbackContext.Category);
        Assert.Equal("Workspace", fallbackContext.WindowTitle);
        Assert.Equal(2002, fallbackContext.ProcessIdentifier);
    }

    /// <summary>Verifies UWP apps hosted in ApplicationFrameHost.exe resolve to the child CoreWindow process, AUMID, and category.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge+Context.captureContext")]
    public async Task CaptureResolvesUwpApplicationFrameHostToChildCoreWindowAndAumid()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 999)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(301),
                ProcessId: 3300,
                ImagePath: @"C:\Program Files\WindowsApps\HxOutlook\HxOutlook.exe",
                ExecutableName: "HxOutlook.exe",
                FileDescription: "Mail",
                WindowTitle: "Inbox - Work",
                ApplicationUserModelId: "microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.mail",
                IsApplicationFrameHost: true),
        };
        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (_, _) => new UiaEnrichedContext(
                FocusedProcessId: 3300,
                IsPassword: false,
                RawSelectedText: "Re: Q4 Launch",
                RawSurroundingText: "Hi team, Re: Q4 Launch looks ready.",
                SelectedLocationUtf16: 9,
                SelectedLengthUtf16: 13),
        };
        FakeTimeProvider timeProvider = new();
        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider);

        ActiveAppContext baseline = reader.CaptureBaseline();
        Assert.Equal("Mail", baseline.AppName);
        Assert.Equal("microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.mail", baseline.BundleId);
        Assert.Equal("Email", baseline.Category);
        Assert.Equal(3300, baseline.ProcessIdentifier);

        // When AUMID has no keyword match, WindowsAppCatalog still categorizes via child exe fallback.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(302),
            ProcessId: 3301,
            ImagePath: @"C:\Program Files\WindowsApps\Vendor\HxOutlook.exe",
            ExecutableName: "HxOutlook.exe",
            FileDescription: "Vendor App",
            WindowTitle: "Draft",
            ApplicationUserModelId: "Vendor.OpaquePackageId_9z!App",
            IsApplicationFrameHost: true);

        ActiveAppContext catalogFallback = reader.CaptureBaseline();
        Assert.Equal("Vendor.OpaquePackageId_9z!App", catalogFallback.BundleId);
        Assert.Equal("Email", catalogFallback.Category);

        ActiveAppContext enriched = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal("Vendor.OpaquePackageId_9z!App", enriched.BundleId);
        Assert.Equal("Re: Q4 Launch", enriched.SelectedText);
        Assert.Equal("Hi team, Re: Q4 Launch looks ready.", enriched.SurroundingText);
    }

    /// <summary>Verifies enriched UIA capture runs on a dedicated single-instance STA thread and sanitizes selection and surrounding text.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge+Context.captureContextAsync")]
    public async Task CaptureAsyncEnrichesSelectionAndBalancedSurroundingTextOnDedicatedSingleStaThread()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string emojiPrefix = new string('a', 199) + "👩‍🔬" + new string('c', 495);
        string fullDoc = emojiPrefix + "CURSOR_ANCHOR" + "🚀" + new string('b', 700);
        int callerThreadId = Environment.CurrentManagedThreadId;

        FakeProcessInspector processInspector = new(currentProcessId: 999)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(401),
                ProcessId: 4400,
                ImagePath: @"C:\Program Files\Microsoft VS Code\Code.exe",
                ExecutableName: "Code.exe",
                FileDescription: "Visual Studio Code",
                WindowTitle: "Program.cs — svaram"),
        };

        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (_, _) => new UiaEnrichedContext(
                FocusedProcessId: 4400,
                IsPassword: false,
                RawSelectedText: "  " + new string('x', 1350) + "  ",
                RawSurroundingText: fullDoc,
                SelectedLocationUtf16: emojiPrefix.Length,
                SelectedLengthUtf16: 6),
        };

        FakeTimeProvider timeProvider = new();
        using (UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider))
        {
            ActiveAppContext first = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            ActiveAppContext second = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);

            Assert.Equal("Visual Studio Code", first.AppName);
            Assert.Equal("code.exe", first.BundleId);
            Assert.Equal("Code / IDE", first.Category);
            Assert.Equal("Program.cs — svaram", first.WindowTitle);
            Assert.EndsWith("\n...[truncated]", first.SelectedText, StringComparison.Ordinal);
            Assert.StartsWith("... ", first.SurroundingText, StringComparison.Ordinal);
            Assert.EndsWith(" ...", first.SurroundingText, StringComparison.Ordinal);
            Assert.Contains("CURSOR_ANCHOR🚀", first.SurroundingText, StringComparison.Ordinal);
            Assert.DoesNotContain('\uFFFD', first.SurroundingText);

            Assert.Equal(first, second);
            Assert.Equal(1, uiaBackend.InitializeCount);
            Assert.Equal(2, uiaBackend.CaptureCount);
            Assert.Single(uiaBackend.ObservedThreadIds);
            Assert.NotEqual(callerThreadId, uiaBackend.ObservedThreadIds.Single());
            if (OperatingSystem.IsWindows())
            {
                Assert.All(uiaBackend.ObservedApartments, state => Assert.Equal(ApartmentState.STA, state));
            }
        }

        Assert.Equal(1, uiaBackend.DisposeCount);
        Assert.Equal(uiaBackend.InitializeThreadId, uiaBackend.DisposeThreadId);
    }

    /// <summary>Verifies IsPassword skips all selected and surrounding text even if raw fields were populated.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.axSanitizationAndBrowserRouting")]
    public async Task CaptureAsyncSkipsTextWhenIsPasswordIsTrue()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 999)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(501),
                ProcessId: 5500,
                ImagePath: @"C:\Program Files\1Password\1Password.exe",
                ExecutableName: "1Password.exe",
                FileDescription: "1Password",
                WindowTitle: "Unlock Vault"),
        };

        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (_, _) => new UiaEnrichedContext(
                FocusedProcessId: 5500,
                IsPassword: true,
                RawSelectedText: "TOP_SECRET_CREDENTIAL",
                RawSurroundingText: "MASTER_PASSWORD_FIELD",
                SelectedLocationUtf16: 0,
                SelectedLengthUtf16: 6),
        };

        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: new FakeTimeProvider());
        ActiveAppContext context = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);

        Assert.True(context.IsSecureField);
        Assert.Equal(string.Empty, context.SelectedText);
        Assert.Equal(string.Empty, context.SurroundingText);
        Assert.Equal("Unlock Vault", context.WindowTitle);
        Assert.Equal("1Password", context.AppName);
    }

    /// <summary>Verifies Chrome, Edge, and Firefox extract browser DocumentName with query and fragment stripped.</summary>
    [Theory]
    [Trait("Parity", "AccessibilityAndHotkeyTests.axSanitizationAndBrowserRouting")]
    [InlineData("chrome.exe", "Google Chrome", "https://github.com/org/repo/pull/42?token=secret123#diff-1", "pull/42")]
    [InlineData("msedge.exe", "Microsoft Edge", "github.com/org/repo/pull/42?token=secret123#diff-1", "pull/42")]
    [InlineData("firefox.exe", "Firefox", "https://docs.google.com/document/d/123?usp=sharing#heading=h.1", "d/123")]
    [InlineData("msedge.exe", "Microsoft Edge", "example.com?token=secret#frag", "example.com")]
    [InlineData("chrome.exe", "Google Chrome", "file:///C:/Users/Dev/Projects/svaram/App.cs?x=1#line=10", "svaram/App.cs")]
    public async Task CaptureAsyncExtractsBrowserAddressBarForChromeEdgeFirefoxAndStripsQueryAndFragment(
        string exeName,
        string fileDescription,
        string rawAddress,
        string expectedDocumentName)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 999)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(601),
                ProcessId: 6600,
                ImagePath: $@"C:\Program Files\Browser\{exeName}",
                ExecutableName: exeName,
                FileDescription: fileDescription,
                WindowTitle: "Pull Request #42"),
        };

        UiaCaptureRequest? observedRequest = null;
        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (req, _) =>
            {
                observedRequest = req;
                return new UiaEnrichedContext(
                    FocusedProcessId: 6600,
                    IsPassword: false,
                    RawSelectedText: "Looks good",
                    RawSurroundingText: "Review comment: Looks good",
                    SelectedLocationUtf16: 16,
                    SelectedLengthUtf16: 10,
                    RawBrowserAddress: rawAddress);
            },
        };

        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: new FakeTimeProvider());
        ActiveAppContext context = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);

        Assert.NotNull(observedRequest);
        Assert.True(observedRequest.ShouldProbeBrowserAddressBar);
        Assert.True(context.IsBrowserApp);
        Assert.Equal(expectedDocumentName, context.DocumentName);
        Assert.DoesNotContain("secret", context.DocumentName, StringComparison.Ordinal);
        Assert.DoesNotContain('#', context.DocumentName);
        Assert.DoesNotContain('?', context.DocumentName);
    }

    /// <summary>Verifies Svaram never reads window titles or UIA text from its own windows, even during focus races.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge.isIgnoredTarget")]
    public async Task CaptureBaselineAndAsyncNeverReadTextFromSvaramOwnWindows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 1000)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(701),
                ProcessId: 1000,
                ImagePath: @"C:\Program Files\Svaram\Svaram.exe",
                ExecutableName: "Svaram.exe",
                FileDescription: "Svaram",
                WindowTitle: "Private Transcripts Content"),
        };
        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (_, _) => throw new InvalidOperationException("UIA must never run for Svaram own windows."),
        };
        FakeForegroundWatcher foregroundWatcher = new()
        {
            OwnProcessId = 1000,
            IsOwnTextFieldFocused = true,
            LastTargetApp = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", windowTitle: "ShouldBeCleared", selectedText: "Stale", processIdentifier: 2000),
        };

        using UiaContextReader reader = new(processInspector, uiaBackend, foregroundWatcher, new FakeTimeProvider());

        // 1. Own text field focused (e.g. Preferences / Vocabulary): returns Svaram identity with zero text/title and skips UIA.
        ActiveAppContext ownFieldCtx = reader.CaptureBaseline();
        Assert.Equal("Svaram", ownFieldCtx.AppName);
        Assert.Equal("svaram.exe", ownFieldCtx.BundleId);
        Assert.Equal(1000, ownFieldCtx.ProcessIdentifier);
        Assert.Equal(string.Empty, ownFieldCtx.WindowTitle);
        Assert.Equal(string.Empty, ownFieldCtx.SelectedText);
        Assert.Equal(string.Empty, ownFieldCtx.SurroundingText);
        Assert.Equal(string.Empty, ownFieldCtx.DocumentName);

        ActiveAppContext ownFieldAsync = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal(ownFieldCtx, ownFieldAsync);
        Assert.Equal(0, uiaBackend.CaptureCount);

        // 2. Own non-text surface focused (e.g. pill/header): falls back to LastTargetApp without cursor text and still skips UIA.
        foregroundWatcher.IsOwnTextFieldFocused = false;
        ActiveAppContext fallbackCtx = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal("Notepad", fallbackCtx.AppName);
        Assert.Equal("notepad.exe", fallbackCtx.BundleId);
        Assert.Equal(string.Empty, fallbackCtx.WindowTitle);
        Assert.Equal(string.Empty, fallbackCtx.SelectedText);
        Assert.Equal(0, uiaBackend.CaptureCount);

        // 3. Focus race: baseline was Notepad, but by the time UIA GetFocusedElement runs, focused element belongs to Svaram PID.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(702),
            ProcessId: 2000,
            ImagePath: @"C:\Windows\System32\notepad.exe",
            ExecutableName: "notepad.exe",
            FileDescription: "Notepad",
            WindowTitle: "Notes.txt");
        uiaBackend.Handler = (_, _) => new UiaEnrichedContext(
            FocusedProcessId: 1000,
            IsPassword: false,
            RawSelectedText: "Own App Secret",
            RawSurroundingText: "Own App Surrounding",
            SelectedLocationUtf16: 0,
            SelectedLengthUtf16: 3,
            RawBrowserAddress: "https://internal.local/secret");

        ActiveAppContext racedCtx = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal("Notepad", racedCtx.AppName);
        Assert.Equal(string.Empty, racedCtx.SelectedText);
        Assert.Equal(string.Empty, racedCtx.SurroundingText);
        Assert.Equal(string.Empty, racedCtx.DocumentName);
    }

    /// <summary>Verifies 180 ms budget, 50 ms minimum floor, late result dropping, cancellation, and out-of-order completion.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityBridge+Context.captureContextAsync")]
    public async Task CaptureAsyncEnforces180MsBudgetDropsLateResultsAndHandlesOutOfOrderCompletion()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider timeProvider = new();
        FakeProcessInspector processInspector = new(currentProcessId: 999)
        {
            ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(801),
                ProcessId: 8000,
                ImagePath: @"C:\Windows\System32\notepad.exe",
                ExecutableName: "notepad.exe",
                FileDescription: "Notepad",
                WindowTitle: "Slow Doc.txt"),
        };

        ManualResetEventSlim slowStarted = new(false);
        ManualResetEventSlim releaseSlow = new(false);
        int callNum = 0;

        FakeUiAutomationBackend uiaBackend = new()
        {
            Handler = (_, _) =>
            {
                int current = Interlocked.Increment(ref callNum);
                if (current == 1)
                {
                    slowStarted.Set();
                    releaseSlow.Wait(TimeSpan.FromSeconds(5), CancellationToken.None);
                    return new UiaEnrichedContext(8000, false, "LATE SELECTION", "LATE SURROUNDING", 0, 4);
                }

                return new UiaEnrichedContext(8100, false, "FAST SELECTION", "FAST SURROUNDING", 0, 4);
            },
        };

        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider);

        // 1. Slow capture hits exact 180ms budget boundary and returns baseline.
        Task<ActiveAppContext> slowTask = reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.True(slowStarted.Wait(TimeSpan.FromSeconds(5), ct));
        timeProvider.Advance(TimeSpan.FromMilliseconds(179));
        Assert.False(slowTask.IsCompleted);
        timeProvider.Advance(TimeSpan.FromMilliseconds(1));

        ActiveAppContext timedOutResult = await slowTask;
        Assert.Equal("Notepad", timedOutResult.AppName);
        Assert.Equal("Slow Doc.txt", timedOutResult.WindowTitle);
        Assert.Equal(string.Empty, timedOutResult.SelectedText);

        // 2. Out-of-order completion: switch target to VS Code and enqueue Call #2 while Call #1 is completing late.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(802),
            ProcessId: 8100,
            ImagePath: @"C:\Program Files\Microsoft VS Code\Code.exe",
            ExecutableName: "Code.exe",
            FileDescription: "Visual Studio Code",
            WindowTitle: "Fast.cs");

        Task<ActiveAppContext> fastTask = reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        releaseSlow.Set();

        ActiveAppContext fastResult = await fastTask;
        Assert.Equal("Visual Studio Code", fastResult.AppName);
        Assert.Equal("FAST SELECTION", fastResult.SelectedText);
        Assert.Equal("FAST SURROUNDING", fastResult.SurroundingText);

        // 3. Minimum 50ms budget floor when budget < 50ms.
        ManualResetEventSlim holdFloor = new(false);
        ManualResetEventSlim floorEntered = new(false);
        uiaBackend.Handler = (_, _) =>
        {
            floorEntered.Set();
            holdFloor.Wait(TimeSpan.FromSeconds(5), CancellationToken.None);
            return new UiaEnrichedContext(8100, false, "TOO LATE", "TOO LATE", 0, 3);
        };

        Task<ActiveAppContext> floorTask = reader.CaptureAsync(TimeSpan.FromMilliseconds(5), ct);
        Assert.True(floorEntered.Wait(TimeSpan.FromSeconds(5), ct));
        timeProvider.Advance(TimeSpan.FromMilliseconds(49));
        Assert.False(floorTask.IsCompleted);
        timeProvider.Advance(TimeSpan.FromMilliseconds(1));
        ActiveAppContext floorResult = await floorTask;
        Assert.Equal(string.Empty, floorResult.SelectedText);
        holdFloor.Set();

        // 4. Mid-operation caller cancellation throws OperationCanceledException.
        ManualResetEventSlim holdCancel = new(false);
        ManualResetEventSlim cancelEntered = new(false);
        uiaBackend.Handler = (_, _) =>
        {
            cancelEntered.Set();
            holdCancel.Wait(TimeSpan.FromSeconds(5), CancellationToken.None);
            return new UiaEnrichedContext(8100, false, "IGNORED", "IGNORED", 0, 3);
        };

        using CancellationTokenSource cancelCts = new();
        Task<ActiveAppContext> cancelledTask = reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, cancelCts.Token);
        Assert.True(cancelEntered.Wait(TimeSpan.FromSeconds(5), ct));
        await cancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledTask);
        holdCancel.Set();
    }

    /// <summary>Verifies empty foreground, Unicode (Hindi, Telugu, emoji, combining marks), max lengths, cheap browser gating, faults, and disposal.</summary>
    [Fact]
    public async Task CaptureHandlesEmptyForegroundUnicodeMaxSizesCheapBrowserBudgetFaultsAndDisposal()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 999);
        FakeUiAutomationBackend uiaBackend = new();
        FakeTimeProvider timeProvider = new();

        using (UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider))
        {
            // Empty foreground window returns empty Windows context without invoking UIA.
            processInspector.ForegroundSnapshot = null;
            ActiveAppContext emptyBaseline = reader.CaptureBaseline();
            Assert.Equal(string.Empty, emptyBaseline.AppName);
            Assert.Equal(0, emptyBaseline.ProcessIdentifier);
            ActiveAppContext emptyAsync = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            Assert.Equal(emptyBaseline, emptyAsync);
            Assert.Equal(0, uiaBackend.CaptureCount);

            // Unicode (Hindi, Telugu, ZWJ emoji, combining marks) + maximum lengths.
            string unicodeMix = "नमस्ते తెలుగు e\u0301 👩‍🔬 🇮🇳 ";
            string hugeText = string.Concat(Enumerable.Repeat(unicodeMix, 300));
            processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(901),
                ProcessId: 9001,
                ImagePath: @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                ExecutableName: "chrome.exe",
                FileDescription: "Google Chrome",
                WindowTitle: string.Concat(Enumerable.Repeat("नमस्ते తెలుగు e\u0301 👩‍🔬 ", 30)));

            uiaBackend.Handler = (req, _) =>
            {
                Assert.True(req.ShouldProbeBrowserAddressBar);
                Assert.True(req.AddressBarLookupBudget <= req.TotalBudget);
                return new UiaEnrichedContext(
                    FocusedProcessId: 9001,
                    IsPassword: false,
                    RawSelectedText: hugeText,
                    RawSurroundingText: hugeText,
                    SelectedLocationUtf16: hugeText.Length / 2,
                    SelectedLengthUtf16: 12,
                    RawBrowserAddress: "https://example.com/" + new string('a', 150) + "?secret=1#frag");
            };

            ActiveAppContext unicodeContext = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            Assert.EndsWith("...", unicodeContext.WindowTitle, StringComparison.Ordinal);
            Assert.EndsWith("\n...[truncated]", unicodeContext.SelectedText, StringComparison.Ordinal);
            Assert.StartsWith("... ", unicodeContext.SurroundingText, StringComparison.Ordinal);
            Assert.EndsWith(" ...", unicodeContext.SurroundingText, StringComparison.Ordinal);
            Assert.True(unicodeContext.DocumentName.Length <= ContextSanitizer.DefaultMaxDocumentNameLength);
            Assert.DoesNotContain("secret", unicodeContext.DocumentName, StringComparison.Ordinal);

            // When budget is tiny (clamped to 50ms minimum), browser address bar probe is disabled to stay cheap.
            UiaCaptureRequest? lowBudgetRequest = null;
            uiaBackend.Handler = (req, _) =>
            {
                lowBudgetRequest = req;
                return new UiaEnrichedContext(9001, false, "ok", "ok", 0, 2);
            };
            await reader.CaptureAsync(TimeSpan.FromMilliseconds(50), ct);
            Assert.NotNull(lowBudgetRequest);
            Assert.False(lowBudgetRequest.ShouldProbeBrowserAddressBar);

            // Non-browser app never requests address bar probe even with ample budget.
            processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
                WindowHandle: new IntPtr(902),
                ProcessId: 9002,
                ImagePath: @"C:\Windows\System32\notepad.exe",
                ExecutableName: "notepad.exe",
                FileDescription: "Notepad",
                WindowTitle: "Doc.txt");
            UiaCaptureRequest? nonBrowserRequest = null;
            uiaBackend.Handler = (req, _) =>
            {
                nonBrowserRequest = req;
                return new UiaEnrichedContext(9002, false, "sel", "sur", 0, 3, RawBrowserAddress: "https://ignored.example/x");
            };
            ActiveAppContext nonBrowserResult = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            Assert.NotNull(nonBrowserRequest);
            Assert.False(nonBrowserRequest.ShouldProbeBrowserAddressBar);
            Assert.Equal(string.Empty, nonBrowserResult.DocumentName);

            // UIA exception falls back gracefully to baseline without poisoning subsequent calls.
            uiaBackend.Handler = (_, _) => throw new InvalidOperationException("Simulated RPC_E_DISCONNECTED");
            ActiveAppContext faulted = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            Assert.Equal("Notepad", faulted.AppName);
            Assert.Equal("Doc.txt", faulted.WindowTitle);
            Assert.Equal(string.Empty, faulted.SelectedText);

            uiaBackend.Handler = (_, _) => new UiaEnrichedContext(9002, false, "Recovered", "Recovered", 0, 9);
            ActiveAppContext recovered = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
            Assert.Equal("Recovered", recovered.SelectedText);
        }

        // Disposed reader rejects further calls and Dispose is idempotent.
        UiaContextReader disposedReader = new(processInspector, uiaBackend, timeProvider: timeProvider);
        disposedReader.Dispose();
        disposedReader.Dispose();
        Assert.Throws<ObjectDisposedException>(() => disposedReader.CaptureBaseline());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => disposedReader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct));

        // Parameterless constructor initializes cleanly and disposes without requiring CaptureAsync.
        using UiaContextReader defaultCtorReader = new();
        Assert.NotNull(defaultCtorReader);
    }

    /// <summary>Verifies pre-canceled tokens, process inspector faults, zero window handles, AUMID-only fallback, and concurrent STA dispatch.</summary>
    [Fact]
    public async Task CaptureHandlesPreCanceledTokenProcessFaultZeroHwndAumidFallbackAndConcurrentCalls()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeProcessInspector processInspector = new(currentProcessId: 999);
        FakeUiAutomationBackend uiaBackend = new();
        FakeTimeProvider timeProvider = new();

        using UiaContextReader reader = new(processInspector, uiaBackend, timeProvider: timeProvider);

        // 1. Pre-canceled token throws OperationCanceledException immediately without touching UIA.
        using CancellationTokenSource preCanceled = new();
        await preCanceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, preCanceled.Token));

        // 2. Process inspector exception falls back cleanly to empty context without crashing.
        processInspector.CaptureException = new InvalidOperationException("Access denied");
        ActiveAppContext processFaultCtx = reader.CaptureBaseline();
        Assert.Equal(string.Empty, processFaultCtx.AppName);
        Assert.Equal(0, processFaultCtx.ProcessIdentifier);
        processInspector.CaptureException = null;

        // 3. Zero HWND skips UIA even when ProcessId > 0.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: IntPtr.Zero,
            ProcessId: 4242,
            ImagePath: string.Empty,
            ExecutableName: string.Empty,
            FileDescription: string.Empty,
            WindowTitle: "Hosted",
            ApplicationUserModelId: "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App",
            IsApplicationFrameHost: true);
        ActiveAppContext aumidOnly = await reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", aumidOnly.AppName);
        Assert.Equal("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", aumidOnly.BundleId);
        Assert.Equal("Code / IDE", aumidOnly.Category);
        Assert.Equal(0, uiaBackend.CaptureCount);

        // 4. Concurrent callers execute sequentially on the single STA thread with zero lost results.
        processInspector.ForegroundSnapshot = new PlatformWindowProcessSnapshot(
            WindowHandle: new IntPtr(5150),
            ProcessId: 5150,
            ImagePath: @"C:\Windows\System32\notepad.exe",
            ExecutableName: "notepad.exe",
            FileDescription: "Notepad",
            WindowTitle: "Concurrent.txt");
        int counter = 0;
        uiaBackend.Handler = (_, _) =>
        {
            int n = Interlocked.Increment(ref counter);
            return new UiaEnrichedContext(5150, false, $"Sel-{n}", $"Sur-{n}", 0, 5);
        };

        Task<ActiveAppContext>[] concurrent = Enumerable.Range(0, 8)
            .Select(_ => reader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct))
            .ToArray();
        ActiveAppContext[] results = await Task.WhenAll(concurrent);
        Assert.Equal(8, results.Length);
        Assert.All(results, r => Assert.StartsWith("Sel-", r.SelectedText, StringComparison.Ordinal));
        Assert.Equal(1, uiaBackend.InitializeCount);
        Assert.Single(uiaBackend.ObservedThreadIds);
    }

    /// <summary>Verifies BrowserAddressBarSanitizer handles empty, query-only, fragment-only, whitespace, userinfo, and scheme-less inputs.</summary>
    [Theory]
    [InlineData(null, "")]
    [InlineData("   \r\n\t ", "")]
    [InlineData("?token=secret", "")]
    [InlineData("#fragment", "")]
    [InlineData("https://user:pass@example.com:8443/a/b/c?x=1#y", "b/c")]
    [InlineData("https://example.com\r\n/org/repo?secret=1#hash", "org/repo")]
    [InlineData("about:blank", "blank")]
    public void BrowserAddressBarSanitizerHandlesEdgeInputs(string? rawAddress, string expected)
    {
        Assert.Equal(expected, BrowserAddressBarSanitizer.Sanitize(rawAddress));
    }

    private sealed class FakeProcessInspector(int currentProcessId) : IPlatformProcessInspector
    {
        public int CurrentProcessId => currentProcessId;

        public PlatformWindowProcessSnapshot? ForegroundSnapshot { get; set; }

        public Exception? CaptureException { get; set; }

        public PlatformWindowProcessSnapshot? CaptureForegroundWindow() =>
            CaptureException is not null ? throw CaptureException : ForegroundSnapshot;
    }

    private sealed class FakeUiAutomationBackend : IUiAutomationBackend
    {
        private readonly HashSet<int> _observedThreadIds = [];
        private readonly List<ApartmentState> _observedApartments = [];
        private readonly Lock _gate = new();

        public Func<UiaCaptureRequest, CancellationToken, UiaEnrichedContext>? Handler { get; set; }

        public int InitializeCount { get; private set; }

        public int CaptureCount { get; private set; }

        public int DisposeCount { get; private set; }

        public int InitializeThreadId { get; private set; }

        public int DisposeThreadId { get; private set; }

        public IReadOnlyCollection<int> ObservedThreadIds
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return [.. _observedThreadIds];
                }
            }
        }

        public IReadOnlyList<ApartmentState> ObservedApartments
        {
            get
            {
                using (_gate.EnterScope())
                {
                    return [.. _observedApartments];
                }
            }
        }

        public void Initialize()
        {
            using (_gate.EnterScope())
            {
                InitializeCount++;
                InitializeThreadId = Environment.CurrentManagedThreadId;
                _observedThreadIds.Add(InitializeThreadId);
                _observedApartments.Add(Thread.CurrentThread.GetApartmentState());
            }
        }

        public UiaEnrichedContext CaptureFocusedContext(UiaCaptureRequest request, CancellationToken cancellationToken)
        {
            using (_gate.EnterScope())
            {
                CaptureCount++;
                _observedThreadIds.Add(Environment.CurrentManagedThreadId);
                _observedApartments.Add(Thread.CurrentThread.GetApartmentState());
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Handler is null
                ? new UiaEnrichedContext(request.TargetProcessId, false, null, null, null, null)
                : Handler(request, cancellationToken);
        }

        public void Dispose()
        {
            using (_gate.EnterScope())
            {
                DisposeCount++;
                DisposeThreadId = Environment.CurrentManagedThreadId;
            }
        }
    }

    private sealed class FakeForegroundWatcher : IForegroundWatcher
    {
        public int OwnProcessId { get; set; }

        public bool IsOwnAppFrontmost => false;

        public bool IsOwnTextFieldFocused { get; set; }

        public ActiveAppContext LastTargetApp { get; set; } = ActiveAppContext.Empty;

        public event EventHandler<ActiveAppContext>? TargetAppChanged
        {
            add { }
            remove { }
        }

        public void StartMonitoring()
        {
        }

        public void StopMonitoring()
        {
        }

        public bool IsForegroundTarget(ActiveAppContext target) => false;

        public Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public void Dispose()
        {
        }
    }
}
