using System.Collections.Concurrent;
using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Reads foreground process identity and bounded UI Automation cursor context on a dedicated STA thread.</summary>
// macOS: AccessibilityBridge+Context.swift (captureContext, captureContextAsync)
public sealed class UiaContextReader : IContextReader, IDisposable
{
    private static readonly ActiveAppContext EmptyWindowsContext = new(appName: string.Empty);
    private static readonly TimeSpan MinimumTotalBudgetForBrowserProbe = TimeSpan.FromMilliseconds(80);
    private static readonly TimeSpan ReservedTextBudgetBeforeBrowserProbe = TimeSpan.FromMilliseconds(45);
    private static readonly TimeSpan StaShutdownJoinTimeout = TimeSpan.FromMilliseconds(500);

    private readonly IPlatformProcessInspector _processInspector;
    private readonly IUiAutomationBackend _uiAutomationBackend;
    private readonly IForegroundWatcher? _foregroundWatcher;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _staLifecycleLock = new();

    private BlockingCollection<StaWorkItem>? _workQueue;
    private Thread? _staThread;
    private int _disposed;

    /// <summary>Initializes a new <see cref="UiaContextReader"/> backed by Win32 process queries and UI Automation.</summary>
    public UiaContextReader(
        IForegroundWatcher? foregroundWatcher = null,
        TimeProvider? timeProvider = null)
        : this(
            new Win32ProcessInspector(),
            new Win32UiAutomationBackend(timeProvider ?? TimeProvider.System),
            foregroundWatcher,
            timeProvider)
    {
    }

    internal UiaContextReader(
        IPlatformProcessInspector processInspector,
        IUiAutomationBackend uiAutomationBackend,
        IForegroundWatcher? foregroundWatcher = null,
        TimeProvider? timeProvider = null)
    {
        _processInspector = processInspector ?? throw new ArgumentNullException(nameof(processInspector));
        _uiAutomationBackend = uiAutomationBackend ?? throw new ArgumentNullException(nameof(uiAutomationBackend));
        _foregroundWatcher = foregroundWatcher;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Captures immediate foreground application identity and category without calling UI Automation.</summary>
    // macOS: AccessibilityBridge.captureContext
    public ActiveAppContext CaptureBaseline()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        (ActiveAppContext context, _, _) = ResolveForegroundBaseline();
        return context;
    }

    /// <summary>Captures enriched window, browser document, selection, and surrounding text within <paramref name="budget"/>.</summary>
    // macOS: AccessibilityBridge.captureContextAsync
    public async Task<ActiveAppContext> CaptureAsync(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        cancellationToken.ThrowIfCancellationRequested();

        (ActiveAppContext baseline, IntPtr windowHandle, bool skipUiAutomation) = ResolveForegroundBaseline();
        if (skipUiAutomation || baseline.ProcessIdentifier <= 0 || windowHandle == IntPtr.Zero)
        {
            return baseline;
        }

        TimeSpan effectiveBudget = budget < ContextSanitizer.MinimumCaptureBudget
            ? ContextSanitizer.MinimumCaptureBudget
            : budget;

        bool probeBrowser = baseline.IsBrowserApp && effectiveBudget >= MinimumTotalBudgetForBrowserProbe;
        TimeSpan addressBarBudget = probeBrowser
            ? effectiveBudget - ReservedTextBudgetBeforeBrowserProbe
            : TimeSpan.Zero;

        UiaCaptureRequest request = new(
            WindowHandle: windowHandle,
            TargetProcessId: baseline.ProcessIdentifier,
            OwnProcessId: _processInspector.CurrentProcessId,
            ShouldProbeBrowserAddressBar: probeBrowser,
            TotalBudget: effectiveBudget,
            AddressBarLookupBudget: addressBarBudget);

        return await ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            ct => EnrichOnStaThreadAsync(baseline, request, ct),
            effectiveBudget,
            _timeProvider,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Stops the dedicated UI Automation STA thread and releases the single COM instance.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        BlockingCollection<StaWorkItem>? queue;
        Thread? staThread;
        using (_staLifecycleLock.EnterScope())
        {
            queue = _workQueue;
            staThread = _staThread;
        }

        queue?.CompleteAdding();
        if (staThread is not null && staThread.IsAlive)
        {
            _ = staThread.Join(StaShutdownJoinTimeout);
        }
    }

    internal static (ActiveAppContext Context, bool SkipUiAutomation) BuildBaselineFromSnapshot(
        PlatformWindowProcessSnapshot? snapshot,
        int ownProcessId,
        IForegroundWatcher? foregroundWatcher)
    {
        if (snapshot is null || snapshot.ProcessId <= 0)
        {
            return foregroundWatcher is not null && IsValidExternalContext(foregroundWatcher.LastTargetApp, ownProcessId)
                ? (foregroundWatcher.LastTargetApp.WithoutCursorContext(), true)
                : (EmptyWindowsContext, true);
        }

        string exeRaw = (snapshot.ExecutableName ?? string.Empty).Trim();
        string exeLower = exeRaw.ToLowerInvariant();
        string aumid = (snapshot.ApplicationUserModelId ?? string.Empty).Trim();
        string bundleId = aumid.Length > 0 ? aumid : exeLower;

        string fileDesc = (snapshot.FileDescription ?? string.Empty).Trim();
        string appName = fileDesc.Length > 0
            ? fileDesc
            : (exeRaw.Length > 0 ? exeRaw : bundleId);

        if (IsOwnWindow(snapshot.ProcessId, ownProcessId, bundleId, appName))
        {
            if (foregroundWatcher is not null
                && !foregroundWatcher.IsOwnTextFieldFocused
                && IsValidExternalContext(foregroundWatcher.LastTargetApp, ownProcessId))
            {
                return (foregroundWatcher.LastTargetApp.WithoutCursorContext(), true);
            }

            ActiveAppContext ownContext = new(
                appName: appName.Length > 0 ? appName : "Svaram",
                bundleId: bundleId.Length > 0 ? bundleId : "svaram.exe",
                category: "General",
                windowTitle: string.Empty,
                documentName: string.Empty,
                selectedText: string.Empty,
                surroundingText: string.Empty,
                isSecureField: false,
                processIdentifier: snapshot.ProcessId);
            return (ownContext, true);
        }

        string category = ActiveAppContext.Categorize(bundleId, appName);
        if (string.Equals(category, "General", StringComparison.Ordinal)
            && exeLower.Length > 0
            && !string.Equals(bundleId, exeLower, StringComparison.Ordinal))
        {
            category = ActiveAppContext.Categorize(exeLower, appName);
        }

        string windowTitle = ContextSanitizer.SanitizeWindowTitle(snapshot.WindowTitle);

        ActiveAppContext context = new(
            appName: appName,
            bundleId: bundleId,
            category: category,
            windowTitle: windowTitle,
            processIdentifier: snapshot.ProcessId);

        return (context, false);
    }

    private (ActiveAppContext Context, IntPtr WindowHandle, bool SkipUiAutomation) ResolveForegroundBaseline()
    {
        PlatformWindowProcessSnapshot? snapshot = null;
        try
        {
            snapshot = _processInspector.CaptureForegroundWindow();
        }
        catch (Exception)
        {
        }

        (ActiveAppContext context, bool skipUiAutomation) = BuildBaselineFromSnapshot(
            snapshot,
            _processInspector.CurrentProcessId,
            _foregroundWatcher);

        IntPtr windowHandle = snapshot?.WindowHandle ?? IntPtr.Zero;
        return (context, windowHandle, skipUiAutomation);
    }

    private Task<ActiveAppContext> EnrichOnStaThreadAsync(
        ActiveAppContext baseline,
        UiaCaptureRequest request,
        CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Task.FromResult(baseline);
        }

        BlockingCollection<StaWorkItem> queue = EnsureStaWorkerStarted();
        TaskCompletionSource<ActiveAppContext> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        StaWorkItem item = new(baseline, request, completion, cancellationToken);

        try
        {
            if (!queue.TryAdd(item))
            {
                return Task.FromResult(baseline);
            }
        }
        catch (InvalidOperationException)
        {
            return Task.FromResult(baseline);
        }

        return completion.Task;
    }

    private BlockingCollection<StaWorkItem> EnsureStaWorkerStarted()
    {
        using (_staLifecycleLock.EnterScope())
        {
            if (_workQueue is not null)
            {
                return _workQueue;
            }

            BlockingCollection<StaWorkItem> queue = [];
            Thread thread = new(() => RunStaWorkerLoop(queue))
            {
                Name = "Svaram.UiaContextWorker",
                IsBackground = true,
            };

            if (OperatingSystem.IsWindows())
            {
                thread.SetApartmentState(ApartmentState.STA);
            }

            _workQueue = queue;
            _staThread = thread;
            thread.Start();
            return queue;
        }
    }

    private void RunStaWorkerLoop(BlockingCollection<StaWorkItem> queue)
    {
        try
        {
            _uiAutomationBackend.Initialize();
        }
        catch (Exception)
        {
        }

        try
        {
            foreach (StaWorkItem item in queue.GetConsumingEnumerable())
            {
                if (item.CancellationToken.IsCancellationRequested || Volatile.Read(ref _disposed) != 0)
                {
                    _ = item.Completion.TrySetResult(item.Baseline);
                    continue;
                }

                try
                {
                    UiaEnrichedContext enriched = _uiAutomationBackend.CaptureFocusedContext(item.Request, item.CancellationToken);
                    if (item.CancellationToken.IsCancellationRequested)
                    {
                        _ = item.Completion.TrySetResult(item.Baseline);
                        continue;
                    }

                    ActiveAppContext mapped = ApplyEnrichedContext(item.Baseline, enriched, item.Request.OwnProcessId);
                    _ = item.Completion.TrySetResult(mapped);
                }
                catch (OperationCanceledException)
                {
                    _ = item.Completion.TrySetResult(item.Baseline);
                }
                catch (Exception)
                {
                    _ = item.Completion.TrySetResult(item.Baseline);
                }
            }
        }
        finally
        {
            try
            {
                _uiAutomationBackend.Dispose();
            }
            catch (Exception)
            {
            }
            finally
            {
                queue.Dispose();
            }
        }
    }

    private static ActiveAppContext ApplyEnrichedContext(
        ActiveAppContext baseline,
        UiaEnrichedContext enriched,
        int ownProcessId)
    {
        if (ownProcessId > 0 && enriched.FocusedProcessId == ownProcessId)
        {
            return baseline.WithoutCursorContext();
        }

        bool isSecure = ContextSanitizer.IsSecureField(enriched.IsPassword);
        string selectedText = isSecure
            ? string.Empty
            : ContextSanitizer.CapSelectedText(enriched.RawSelectedText);

        string surroundingText = isSecure
            ? string.Empty
            : ContextSanitizer.ExtractBalancedSurroundingText(
                enriched.RawSurroundingText,
                enriched.SelectedLocationUtf16,
                enriched.SelectedLengthUtf16);

        string documentName = baseline.IsBrowserApp && !string.IsNullOrWhiteSpace(enriched.RawBrowserAddress)
            ? BrowserAddressBarSanitizer.Sanitize(enriched.RawBrowserAddress)
            : string.Empty;

        return baseline with
        {
            DocumentName = documentName,
            SelectedText = selectedText,
            SurroundingText = surroundingText,
            IsSecureField = isSecure,
        };
    }

    private static bool IsValidExternalContext(ActiveAppContext? context, int ownProcessId) =>
        context is not null
        && context.ProcessIdentifier > 0
        && !IsOwnWindow(context.ProcessIdentifier, ownProcessId, context.BundleId, context.AppName);

    private static bool IsOwnWindow(int pid, int ownProcessId, string bundleId, string appName) =>
        (ownProcessId > 0 && pid == ownProcessId)
        || string.Equals(bundleId, "svaram.exe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bundleId, "svara.exe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bundleId, "com.deepakganapathi.svaram", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bundleId, "com.deepakganapathi.svara", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bundleId, "com.deepakganapathi.svaram.exe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bundleId, ActiveAppContext.Studio.BundleId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(appName, "Svaram", StringComparison.OrdinalIgnoreCase)
        || string.Equals(appName, "Svara", StringComparison.OrdinalIgnoreCase);

    private sealed record StaWorkItem(
        ActiveAppContext Baseline,
        UiaCaptureRequest Request,
        TaskCompletionSource<ActiveAppContext> Completion,
        CancellationToken CancellationToken);
}
