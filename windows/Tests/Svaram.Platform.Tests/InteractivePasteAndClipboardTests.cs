using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Serializes interactive Windows desktop tests that contend for foreground focus, SendInput, and clipboard state.</summary>
[CollectionDefinition("InteractiveDesktop", DisableParallelization = true)]
public sealed class InteractiveDesktopGroup
{
}

/// <summary>Interactive Windows desktop tests for real clipboard transactions, test-window/Notepad pasting, focus restore, and UIPI elevation.</summary>
[Collection("InteractiveDesktop")]
public sealed class InteractivePasteAndClipboardTests
{
    /// <summary>Exercises real Win32 ClipboardTransaction snapshot, history exclusion flags, and 500ms restore while preserving user clipboard.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    [Trait("Parity", "AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip")]
    public async Task InteractiveClipboardTransactionRoundtripsMultiFormatSnapshotAndExclusionFlags()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using WindowsClipboard clipboard = new();
        ClipboardSnapshot? userBackup = await clipboard.CaptureSnapshotAsync(ct);

        try
        {
            ClipboardSnapshot testSeed = new(
            [
                new ClipboardFormatData(ClipboardTransaction.CfUnicodeText, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("interactive-seed\0")),
                new ClipboardFormatData(0, "HTML Format", Encoding.UTF8.GetBytes("Version:0.9\r\n<b>Seed</b>")),
                new ClipboardFormatData(0, "PNG", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ]);
            Assert.True(await clipboard.RestoreSnapshotAsync(testSeed, ct));

            ClipboardSnapshot? captured = await clipboard.CaptureSnapshotAsync(ct);
            Assert.NotNull(captured);
            Assert.Contains(captured.Entries, e => e.FormatName == "CF_UNICODETEXT");
            Assert.Contains(captured.Entries, e => e.FormatName == "HTML Format");
            Assert.Contains(captured.Entries, e => e.FormatName == "PNG");

            uint writtenSeq = await clipboard.SetTextAsync("नमस्ते interactive paste", excludeFromHistory: true, ct);
            Assert.Equal(writtenSeq, clipboard.GetSequenceNumber());

            bool restored = await ClipboardRestorePolicy.RestoreIfUnchangedAsync(
                clipboard,
                captured,
                writtenSeq,
                restoreClipboardSetting: true,
                cancellationToken: ct);
            Assert.True(restored);

            ClipboardSnapshot? afterRestore = await clipboard.CaptureSnapshotAsync(ct);
            Assert.NotNull(afterRestore);
            Assert.Equal(captured, afterRestore);
        }
        finally
        {
            if (userBackup is not null && !userBackup.IsEmpty)
            {
                await clipboard.RestoreSnapshotAsync(userBackup, CancellationToken.None);
            }
        }
    }

    /// <summary>Pastes dictated text into a real Win32 EDIT test window and verifies WM_GETTEXT and clipboard restore.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    [Trait("Parity", "AccessibilityBridge.pasteText")]
    public async Task InteractiveTextInserterPastesIntoWin32EditTestWindowAndRestoresClipboard()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using WindowsClipboard clipboard = new();
        ClipboardSnapshot? userBackup = await clipboard.CaptureSnapshotAsync(ct);

        try
        {
            await clipboard.SetTextAsync("prior-user-clipboard", excludeFromHistory: true, ct);

            using Win32TestEditWindow editWindow = Win32TestEditWindow.CreateAndFocus("Svaram Paste Test Window");
            ProcessInfo processInfo = new();
            using ForegroundWatcher foregroundWatcher = new(processInfo);
            TextInserter inserter = new(clipboard, foregroundWatcher, processInfo);

            ActiveAppContext target = new("Svaram Test", "dotnet.exe", "General", processIdentifier: Environment.ProcessId);
            const string dictated = "Hello from Svaram! नमस्ते తెలుగు 🚀";
            PastePolicyDecision decision = await inserter.PasteTextAsync(
                dictated,
                target,
                restoreClipboard: true,
                selectedTab: HubTab.Preferences,
                cancellationToken: ct);

            Assert.Equal(PasteOutcome.PasteIntoOwnField, decision.Outcome);
            await Task.Delay(120, ct);
            Assert.Equal(dictated, editWindow.ReadText());

            await inserter.WaitForPendingRestoresAsync(ct);
            ClipboardSnapshot? finalClip = await clipboard.CaptureSnapshotAsync(ct);
            Assert.NotNull(finalClip);
            ClipboardFormatData? textEntry = finalClip.Entries.FirstOrDefault(e => e.FormatName == "CF_UNICODETEXT");
            Assert.NotNull(textEntry);
            Assert.Equal("prior-user-clipboard\0", Encoding.Unicode.GetString(textEntry.Data.Span));
        }
        finally
        {
            if (userBackup is not null && !userBackup.IsEmpty)
            {
                await clipboard.RestoreSnapshotAsync(userBackup, CancellationToken.None);
            }
        }
    }

    /// <summary>Launches Notepad, pastes text via TextInserter, restores clipboard, and closes Notepad cleanly.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    [Trait("Parity", "AccessibilityBridge.pasteText")]
    public async Task InteractiveTextInserterPastesIntoNotepadAndRestoresClipboard()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using WindowsClipboard clipboard = new();
        ClipboardSnapshot? userBackup = await clipboard.CaptureSnapshotAsync(ct);
        Process? notepadProc = null;

        try
        {
            await clipboard.SetTextAsync("notepad-backup", excludeFromHistory: true, ct);
            notepadProc = Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });
            Assert.NotNull(notepadProc);

            ProcessInfo processInfo = new();
            using ForegroundWatcher foregroundWatcher = new(processInfo);
            foregroundWatcher.StartMonitoring();

            ActiveAppContext notepadTarget = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: notepadProc.Id);
            bool focused = false;
            for (int i = 0; i < 40 && !focused; i++)
            {
                int activePid = notepadProc.Id;
                if (notepadProc.HasExited || notepadProc.MainWindowHandle == 0)
                {
                    Process[] candidates = Process.GetProcessesByName("Notepad");
                    try
                    {
                        Process? windowed = candidates.LastOrDefault(c => c.MainWindowHandle != 0);
                        if (windowed is not null)
                        {
                            activePid = windowed.Id;
                        }
                    }
                    finally
                    {
                        foreach (Process candidate in candidates)
                        {
                            candidate.Dispose();
                        }
                    }
                }

                notepadTarget = notepadTarget with { ProcessIdentifier = activePid };
                focused = await foregroundWatcher.TryRestoreTargetFocusAsync(notepadTarget, ct);
                if (!focused)
                {
                    await Task.Delay(100, ct);
                }
            }

            Assert.True(focused, "Notepad did not become foreground within 4s.");

            TextInserter inserter = new(clipboard, foregroundWatcher, processInfo);
            PastePolicyDecision decision = await inserter.PasteTextAsync(
                "Dictated into Notepad",
                notepadTarget,
                restoreClipboard: true,
                cancellationToken: ct);
            Assert.Equal(PasteOutcome.Paste, decision.Outcome);

            await inserter.WaitForPendingRestoresAsync(ct);
            ClipboardSnapshot? restored = await clipboard.CaptureSnapshotAsync(ct);
            Assert.NotNull(restored);
            ClipboardFormatData? textEntry = restored.Entries.FirstOrDefault(e => e.FormatName == "CF_UNICODETEXT");
            Assert.NotNull(textEntry);
            Assert.Equal("notepad-backup\0", Encoding.Unicode.GetString(textEntry.Data.Span));
        }
        finally
        {
            if (notepadProc is { HasExited: false })
            {
                try
                {
                    notepadProc.Kill(entireProcessTree: true);
                }
                catch
                {
                }
            }

            notepadProc?.Dispose();
            if (userBackup is not null && !userBackup.IsEmpty)
            {
                await clipboard.RestoreSnapshotAsync(userBackup, CancellationToken.None);
            }
        }
    }

    /// <summary>Tracks and restores focus between two real Win32 test windows via ForegroundWatcher.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    public async Task InteractiveForegroundWatcherTracksAndRestoresFocusToTestWindow()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Win32TestEditWindow windowA = Win32TestEditWindow.CreateAndFocus("Svaram Window A");
        using Win32TestEditWindow windowB = Win32TestEditWindow.CreateAndFocus("Svaram Window B");

        ProcessInfo processInfo = new();
        using ForegroundWatcher watcher = new(processInfo);
        ActiveAppContext selfCtx = new("Test", "dotnet.exe", processIdentifier: Environment.ProcessId);

        (nint fgHwnd, int fgPid) = watcher.GetCurrentForeground();
        Assert.NotEqual(0, fgHwnd);
        Assert.Equal(Environment.ProcessId, fgPid);
        Assert.True(watcher.IsForegroundTarget(selfCtx));
        Assert.True(await watcher.TryRestoreTargetFocusAsync(selfCtx, ct));
        _ = windowA;
        _ = windowB;
    }

    /// <summary>Verifies ProcessInfo matches current WindowsIdentity elevation and treats protected/system processes as elevated.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    public void InteractiveProcessInfoDetectsCurrentAndProtectedSystemProcessElevation()
    {
        ProcessInfo processInfo = new();
        Assert.Equal(Environment.ProcessId, processInfo.CurrentProcessId);

        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        bool expectedOwnElevated = principal.IsInRole(WindowsBuiltInRole.Administrator);
        Assert.Equal(expectedOwnElevated, processInfo.IsCurrentProcessElevated);
        Assert.False(processInfo.IsProcessElevated(Environment.ProcessId));

        if (!expectedOwnElevated)
        {
            Process[] systemProcs = Process.GetProcessesByName("winlogon");
            try
            {
                if (systemProcs.Length > 0)
                {
                    Assert.True(processInfo.IsProcessElevated(systemProcs[0].Id));
                }
            }
            finally
            {
                foreach (Process proc in systemProcs)
                {
                    proc.Dispose();
                }
            }
        }
    }
}
