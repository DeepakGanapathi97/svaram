using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Implements <see cref="ITextInserter"/> using Win32 modifier waits, focus guards, layout-mapped Ctrl+V, and clipboard restore.</summary>
public sealed class TextInserter : ITextInserter
{
    /// <summary>Duration awaited after injecting Ctrl+V before verifying clipboard sequence and focus.</summary>
    // macOS: AccessibilityBridge.pasteText (8_000_000 ns)
    public static readonly TimeSpan PasteSettleDelay = TimeSpan.FromMilliseconds(8);

    private const ushort DefaultVirtualKeyV = 0x56;
    private const uint MapVirtualKeyVkToVsc = 0;

    private static readonly int[] PasteBlockingModifierKeys =
    [
        VirtualKeys.LeftWin,
        VirtualKeys.RightWin,
        VirtualKeys.LeftMenu,
        VirtualKeys.RightMenu,
        VirtualKeys.LeftControl,
        VirtualKeys.RightControl,
        VirtualKeys.LeftShift,
        VirtualKeys.RightShift,
    ];

    private readonly IClipboard _clipboard;
    private readonly IForegroundWatcher _foregroundWatcher;
    private readonly IProcessInfo? _processInfo;
    private readonly TimeProvider _timeProvider;
    private readonly Func<string, CancellationToken, Task<bool>>? _ownFieldPasteHandler;
    private readonly ITextInputInterop _inputInterop;
    private readonly Lock _restoreLock = new();
    private readonly List<Task> _pendingRestores = [];

    /// <summary>Initializes a new <see cref="TextInserter"/> backed by Win32 input and keyboard layout APIs.</summary>
    public TextInserter(
        IClipboard clipboard,
        IForegroundWatcher foregroundWatcher,
        IProcessInfo? processInfo = null,
        TimeProvider? timeProvider = null,
        Func<string, CancellationToken, Task<bool>>? ownFieldPasteHandler = null)
        : this(clipboard, foregroundWatcher, processInfo, timeProvider, ownFieldPasteHandler, new Win32TextInputInterop())
    {
    }

    internal TextInserter(
        IClipboard clipboard,
        IForegroundWatcher foregroundWatcher,
        IProcessInfo? processInfo,
        TimeProvider? timeProvider,
        Func<string, CancellationToken, Task<bool>>? ownFieldPasteHandler,
        ITextInputInterop inputInterop)
    {
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _foregroundWatcher = foregroundWatcher ?? throw new ArgumentNullException(nameof(foregroundWatcher));
        _processInfo = processInfo;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _ownFieldPasteHandler = ownFieldPasteHandler;
        _inputInterop = inputInterop ?? throw new ArgumentNullException(nameof(inputInterop));
    }

    /// <inheritdoc />
    public async Task<bool> SendPasteInputAsync(ActiveAppContext targetContext, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(targetContext);
        cancellationToken.ThrowIfCancellationRequested();

        _ = await ModifierReleasePolicy.WaitForReleaseAsync(
            AreAnyPasteBlockingModifiersDown,
            _timeProvider,
            cancellationToken).ConfigureAwait(false);

        int ownPid = _processInfo?.CurrentProcessId ?? _foregroundWatcher.OwnProcessId;
        if (_processInfo is not null
            && !PastePolicy.IsOwnApplication(targetContext, ownPid)
            && targetContext.ProcessIdentifier > 0
            && _processInfo.IsProcessElevated(targetContext.ProcessIdentifier))
        {
            return false;
        }

        if (!_foregroundWatcher.IsForegroundTarget(targetContext))
        {
            bool restored = await _foregroundWatcher.TryRestoreTargetFocusAsync(targetContext, cancellationToken).ConfigureAwait(false);
            if (!restored || !_foregroundWatcher.IsForegroundTarget(targetContext))
            {
                return false;
            }
        }

        uint seqBeforePaste = _clipboard.GetSequenceNumber();
        nint fgHwnd = _inputInterop.GetForegroundWindow();
        if (!SendCtrlVForWindow(fgHwnd))
        {
            return false;
        }

        await Task.Delay(PasteSettleDelay, _timeProvider, cancellationToken).ConfigureAwait(false);

        return _clipboard.GetSequenceNumber() == seqBeforePaste
            && _foregroundWatcher.IsForegroundTarget(targetContext);
    }

    /// <inheritdoc />
    public async Task<bool> PasteIntoOwnFieldAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();

        if (_ownFieldPasteHandler is not null)
        {
            return await _ownFieldPasteHandler(text, cancellationToken).ConfigureAwait(false);
        }

        if (!_foregroundWatcher.IsOwnAppFrontmost || !_foregroundWatcher.IsOwnTextFieldFocused)
        {
            return false;
        }

        _ = await ModifierReleasePolicy.WaitForReleaseAsync(
            AreAnyPasteBlockingModifiersDown,
            _timeProvider,
            cancellationToken).ConfigureAwait(false);

        if (!_foregroundWatcher.IsOwnAppFrontmost || !_foregroundWatcher.IsOwnTextFieldFocused)
        {
            return false;
        }

        uint seqBeforePaste = _clipboard.GetSequenceNumber();
        nint fgHwnd = _inputInterop.GetForegroundWindow();
        if (!SendCtrlVForWindow(fgHwnd))
        {
            return false;
        }

        await Task.Delay(PasteSettleDelay, _timeProvider, cancellationToken).ConfigureAwait(false);

        return _clipboard.GetSequenceNumber() == seqBeforePaste
            && _foregroundWatcher.IsOwnAppFrontmost;
    }

    /// <summary>Executes the full macOS-parity clipboard snapshot, modifier wait, focus guard, paste, and 500 ms restore flow.</summary>
    // macOS: AccessibilityBridge.pasteText(_:into:restoreClipboard:)
    public async Task<PastePolicyDecision> PasteTextAsync(
        string text,
        ActiveAppContext targetContext,
        bool restoreClipboard = false,
        bool autoPaste = true,
        HubTab selectedTab = HubTab.Transcripts,
        OutputMode mode = OutputMode.SmartContextual,
        string? displayStatus = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(targetContext);
        cancellationToken.ThrowIfCancellationRequested();

        int ownPid = _processInfo?.CurrentProcessId ?? _foregroundWatcher.OwnProcessId;
        bool isOwnApp = PastePolicy.IsOwnApplication(targetContext, ownPid);
        bool canSelfPasteIntoOwnField = isOwnApp && _foregroundWatcher.IsOwnTextFieldFocused && selectedTab != HubTab.Transcripts;
        bool targetElevated = !isOwnApp
            && autoPaste
            && targetContext.ProcessIdentifier > 0
            && (_processInfo?.IsProcessElevated(targetContext.ProcessIdentifier) ?? false);

        bool foregroundMatches = true;
        if (autoPaste && ((isOwnApp && canSelfPasteIntoOwnField) || (!isOwnApp && !targetElevated)))
        {
            if (!isOwnApp)
            {
                _ = await ModifierReleasePolicy.WaitForReleaseAsync(
                    AreAnyPasteBlockingModifiersDown,
                    _timeProvider,
                    cancellationToken).ConfigureAwait(false);

                foregroundMatches = _foregroundWatcher.IsForegroundTarget(targetContext);
                if (!foregroundMatches)
                {
                    foregroundMatches = await _foregroundWatcher.TryRestoreTargetFocusAsync(targetContext, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        PastePolicyDecision decision = PastePolicy.Evaluate(
            dictationTarget: DictationTarget.External,
            targetContext: targetContext,
            ownProcessId: ownPid,
            ownWindowFocusedWithTextField: _foregroundWatcher.IsOwnTextFieldFocused,
            selectedTab: selectedTab,
            autoPaste: autoPaste,
            targetElevated: targetElevated,
            foregroundMatchesTarget: foregroundMatches,
            mode: mode,
            displayStatus: displayStatus);

        if (decision.ShouldSendPaste)
        {
            ClipboardSnapshot? previousSnapshot = restoreClipboard
                ? await _clipboard.CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false)
                : null;

            uint writtenSeq = await _clipboard.SetTextAsync(text, excludeFromHistory: true, cancellationToken).ConfigureAwait(false);
            if (_clipboard.GetSequenceNumber() != writtenSeq)
            {
                return new PastePolicyDecision(PasteOutcome.CopyOnlyFocusLost, SystemStrings.CopiedFocusLost);
            }

            bool pasted = decision.Outcome == PasteOutcome.PasteIntoOwnField
                ? await PasteIntoOwnFieldAsync(text, cancellationToken).ConfigureAwait(false)
                : await SendPasteInputAsync(targetContext, cancellationToken).ConfigureAwait(false);

            if (pasted && ClipboardRestorePolicy.ShouldScheduleRestore(restoreClipboard, previousSnapshot))
            {
                ScheduleRestore(previousSnapshot!, writtenSeq);
            }

            if (!pasted && decision.Outcome == PasteOutcome.Paste)
            {
                return new PastePolicyDecision(PasteOutcome.CopyOnlyFocusLost, SystemStrings.CopiedFocusLost);
            }
        }
        else if (decision.ShouldWriteClipboard)
        {
            _ = await _clipboard.SetTextAsync(text, excludeFromHistory: true, cancellationToken).ConfigureAwait(false);
        }

        return decision;
    }

    /// <summary>Awaits completion of any background clipboard restores currently in flight.</summary>
    public async Task WaitForPendingRestoresAsync(CancellationToken cancellationToken = default)
    {
        Task[] snapshot;
        lock (_restoreLock)
        {
            snapshot = [.. _pendingRestores];
        }

        if (snapshot.Length == 0)
        {
            return;
        }

        await Task.WhenAll(snapshot).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private bool AreAnyPasteBlockingModifiersDown()
    {
        foreach (int vk in PasteBlockingModifierKeys)
        {
            if (_inputInterop.IsVirtualKeyDown(vk))
            {
                return true;
            }
        }

        return false;
    }

    private bool SendCtrlVForWindow(nint foregroundHwnd)
    {
        uint threadId = foregroundHwnd != 0 ? _inputInterop.GetWindowThreadProcessId(foregroundHwnd) : 0;
        nint hkl = _inputInterop.GetKeyboardLayout(threadId);
        if (hkl == 0)
        {
            hkl = _inputInterop.GetKeyboardLayout(0);
        }

        short vkScan = _inputInterop.VkKeyScanEx('v', hkl);
        ushort vVirtualKey = vkScan != -1 && ((vkScan >> 8) & 0xFF) == 0
            ? (ushort)(vkScan & 0xFF)
            : DefaultVirtualKeyV;

        ushort controlScanCode = unchecked((ushort)_inputInterop.MapVirtualKeyEx((uint)VirtualKeys.Control, MapVirtualKeyVkToVsc, hkl));
        ushort vScanCode = unchecked((ushort)_inputInterop.MapVirtualKeyEx(vVirtualKey, MapVirtualKeyVkToVsc, hkl));

        return _inputInterop.SendCtrlV(controlScanCode, vVirtualKey, vScanCode) == 4u;
    }

    private void ScheduleRestore(ClipboardSnapshot previousSnapshot, uint writtenSequenceNumber)
    {
        Task restoreTask = RunRestoreSafeAsync(previousSnapshot, writtenSequenceNumber);
        lock (_restoreLock)
        {
            _pendingRestores.Add(restoreTask);
        }

        _ = restoreTask.ContinueWith(
            static (completed, state) => ((TextInserter)state!).RemovePendingRestore(completed),
            this,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void RemovePendingRestore(Task completed)
    {
        lock (_restoreLock)
        {
            _pendingRestores.Remove(completed);
        }
    }

    private async Task RunRestoreSafeAsync(ClipboardSnapshot previousSnapshot, uint writtenSequenceNumber)
    {
        try
        {
            _ = await ClipboardRestorePolicy.RestoreIfUnchangedAsync(
                _clipboard,
                previousSnapshot,
                writtenSequenceNumber,
                restoreClipboardSetting: true,
                timeProvider: _timeProvider,
                cancellationToken: CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
        }
    }
}
