using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies contracts for IHotkeySource, IContextReader, ITextInserter, IForegroundWatcher, and IProcessInfo with fakes.</summary>
public sealed class SystemInterfacesTests
{
    /// <summary>Exercises fake implementations of all Phase 2 platform interfaces including cancellation and out-of-order context reads.</summary>
    [Fact]
    public async Task PlatformInterfacesSupportLifecycleQueriesAndCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        using FakeHotkeySource hotkeySource = new();
        using FakeForegroundWatcher foregroundWatcher = new();
        FakeProcessInfo processInfo = new(ownPid: 100, ownElevated: false, elevatedPids: [300]);
        FakeTextInserter textInserter = new();
        FakeContextReader contextReader = new();

        bool recording = false;
        int startCount = 0;
        int promoteCount = 0;
        int stopCount = 0;
        int cancelCount = 0;

        hotkeySource.StartRequested += (_, _) =>
        {
            recording = true;
            startCount++;
        };
        hotkeySource.PromoteToLockedRequested += (_, _) => promoteCount++;
        hotkeySource.StopRequested += (_, _) =>
        {
            recording = false;
            stopCount++;
        };
        hotkeySource.CancelRequested += (_, _) =>
        {
            recording = false;
            cancelCount++;
        };

        hotkeySource.SelectedHotkey = HotkeyOption.CtrlWin;
        hotkeySource.StartMonitoring(() => recording, () => recording);
        hotkeySource.RaiseStartAndPromote();
        Assert.Equal(1, startCount);
        Assert.Equal(1, promoteCount);
        Assert.True(recording);

        hotkeySource.RaiseStop();
        Assert.Equal(1, stopCount);
        Assert.False(recording);

        hotkeySource.RaiseStartAndPromote();
        hotkeySource.RaiseCancel();
        Assert.Equal(1, cancelCount);
        Assert.False(recording);
        hotkeySource.StopMonitoring();

        foregroundWatcher.StartMonitoring();
        ActiveAppContext notepad = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 200);
        ActiveAppContext adminCmd = new("Command Prompt", "cmd.exe", "Code / IDE", processIdentifier: 300);
        ActiveAppContext? observedTarget = null;
        foregroundWatcher.TargetAppChanged += (_, ctx) => observedTarget = ctx;
        foregroundWatcher.SimulateActivation(notepad);
        Assert.Equal(notepad, observedTarget);
        Assert.Equal(notepad, foregroundWatcher.LastTargetApp);
        Assert.True(foregroundWatcher.IsForegroundTarget(notepad));
        Assert.True(await foregroundWatcher.TryRestoreTargetFocusAsync(notepad, ct));
        foregroundWatcher.StopMonitoring();

        Assert.Equal(100, processInfo.CurrentProcessId);
        Assert.False(processInfo.IsCurrentProcessElevated);
        Assert.False(processInfo.IsProcessElevated(200));
        Assert.True(processInfo.IsProcessElevated(300));
        Assert.False(processInfo.IsProcessElevated(adminCmd.ProcessIdentifier - 100));

        Assert.Equal("Notepad", contextReader.CaptureBaseline().AppName);
        ActiveAppContext enriched = await contextReader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, ct);
        Assert.Equal("Notes.txt", enriched.WindowTitle);

        Assert.True(await textInserter.SendPasteInputAsync(notepad, ct));
        Assert.True(await textInserter.PasteIntoOwnFieldAsync("hello", ct));

        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            contextReader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            textInserter.SendPasteInputAsync(notepad, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            foregroundWatcher.TryRestoreTargetFocusAsync(notepad, cts.Token));
    }

    private sealed class FakeHotkeySource : IHotkeySource
    {
        private Func<bool>? _isRecording;
        private Func<bool>? _isSessionActive;

        public HotkeyOption SelectedHotkey { get; set; } = HotkeyOptionExtensions.Default;

        public CustomHotkeyBinding? CustomHotkey { get; set; }

        public bool AreTriggerModifiersDown => false;

        public event EventHandler? StartRequested;

        public event EventHandler? PromoteToLockedRequested;

        public event EventHandler? StopRequested;

        public event EventHandler? CancelRequested;

        public void StartMonitoring(Func<bool> isRecording, Func<bool> isSessionActive)
        {
            _isRecording = isRecording;
            _isSessionActive = isSessionActive;
        }

        public void StopMonitoring()
        {
            _isRecording = null;
            _isSessionActive = null;
        }

        public void RaiseStartAndPromote()
        {
            if (_isRecording?.Invoke() == false)
            {
                StartRequested?.Invoke(this, EventArgs.Empty);
                PromoteToLockedRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        public void RaiseStop()
        {
            if (_isRecording?.Invoke() == true)
            {
                StopRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        public void RaiseCancel()
        {
            if (_isSessionActive?.Invoke() == true)
            {
                CancelRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Dispose() => StopMonitoring();
    }

    private sealed class FakeContextReader : IContextReader
    {
        public ActiveAppContext CaptureBaseline() => new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 200);

        public Task<ActiveAppContext> CaptureAsync(TimeSpan budget, CancellationToken cancellationToken = default)
        {
            _ = budget;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CaptureBaseline() with { WindowTitle = "Notes.txt" });
        }
    }

    private sealed class FakeTextInserter : ITextInserter
    {
        public Task<bool> SendPasteInputAsync(ActiveAppContext targetContext, CancellationToken cancellationToken = default)
        {
            _ = targetContext;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }

        public Task<bool> PasteIntoOwnFieldAsync(string text, CancellationToken cancellationToken = default)
        {
            _ = text;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }
    }

    private sealed class FakeForegroundWatcher : IForegroundWatcher
    {
        private bool _active;

        public int OwnProcessId => 100;

        public bool IsOwnAppFrontmost => false;

        public bool IsOwnTextFieldFocused => false;

        public ActiveAppContext LastTargetApp { get; private set; } = ActiveAppContext.Empty;

        public event EventHandler<ActiveAppContext>? TargetAppChanged;

        public void StartMonitoring() => _active = true;

        public void StopMonitoring() => _active = false;

        public void SimulateActivation(ActiveAppContext ctx)
        {
            if (_active)
            {
                LastTargetApp = ctx;
                TargetAppChanged?.Invoke(this, ctx);
            }
        }

        public bool IsForegroundTarget(ActiveAppContext target) =>
            target.ProcessIdentifier == LastTargetApp.ProcessIdentifier;

        public Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(target.ProcessIdentifier > 0);
        }

        public void Dispose() => StopMonitoring();
    }

    private sealed class FakeProcessInfo(int ownPid, bool ownElevated, IEnumerable<int> elevatedPids) : IProcessInfo
    {
        private readonly HashSet<int> _elevated = [.. elevatedPids];

        public int CurrentProcessId => ownPid;

        public bool IsCurrentProcessElevated => ownElevated;

        public bool IsProcessElevated(int processId) => _elevated.Contains(processId);
    }
}
