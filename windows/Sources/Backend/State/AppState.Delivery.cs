using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.State;

public sealed partial class AppState
{
    /// <summary>Inserts text into Studio's draft at the current selection or appends a new paragraph.</summary>
    public void InsertIntoStudioDraft(string text)
    {
        (string draft, int cursor) = StudioDraftEditor.Insert(text, StudioDraft, StudioSelection);
        StudioDraft = draft;
        StudioSelection = (cursor, 0);
    }

    private async Task DeliverOutputAsync(
        string output,
        string statusMessage,
        ActiveAppContext context,
        OutputMode mode,
        string? actionTag,
        Guid processingRunId,
        CancellationToken cancellationToken)
    {
        bool isOwnApp = PastePolicy.IsOwnApplication(context, _processInfo.CurrentProcessId);
        bool canSelfPasteIntoOwnField = isOwnApp && _foregroundWatcher.IsOwnTextFieldFocused && SelectedTab != HubTab.Transcripts;
        bool targetElevated = !isOwnApp
            && AutoPasteIntoActiveApp
            && context.ProcessIdentifier > 0
            && _processInfo.IsProcessElevated(context.ProcessIdentifier);

        bool foregroundMatches = true;
        if (AutoPasteIntoActiveApp && ((isOwnApp && canSelfPasteIntoOwnField) || (!isOwnApp && !targetElevated)))
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (OwnsPill(processingRunId))
                {
                    PillState = PillIndicatorState.Processing(SystemStrings.FormatPastingIntoApp(context.AppName));
                }
            }, cancellationToken).ConfigureAwait(false);

            if (!isOwnApp)
            {
                await ModifierReleasePolicy.WaitForReleaseAsync(
                    () => _hotkeySource.AreTriggerModifiersDown,
                    _timeProvider,
                    cancellationToken).ConfigureAwait(false);

                foregroundMatches = _foregroundWatcher.IsForegroundTarget(context);
                if (!foregroundMatches)
                {
                    foregroundMatches = await _foregroundWatcher.TryRestoreTargetFocusAsync(context, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        PastePolicyDecision decision = PastePolicy.Evaluate(
            dictationTarget: DictationTarget.External,
            targetContext: context,
            ownProcessId: _processInfo.CurrentProcessId,
            ownWindowFocusedWithTextField: _foregroundWatcher.IsOwnTextFieldFocused,
            selectedTab: SelectedTab,
            autoPaste: AutoPasteIntoActiveApp,
            targetElevated: targetElevated,
            foregroundMatchesTarget: foregroundMatches,
            mode: mode,
            displayStatus: statusMessage,
            actionTag: actionTag);

        if (decision.ShouldSendPaste)
        {
            ClipboardSnapshot? previousSnapshot = RestoreClipboardAfterPaste
                ? await _clipboard.CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false)
                : null;

            uint writtenSeq = await _clipboard.SetTextAsync(output, excludeFromHistory: true, cancellationToken).ConfigureAwait(false);
            bool pasted = decision.Outcome == PasteOutcome.PasteIntoOwnField
                ? await _textInserter.PasteIntoOwnFieldAsync(output, cancellationToken).ConfigureAwait(false)
                : await _textInserter.SendPasteInputAsync(context, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (pasted && ClipboardRestorePolicy.ShouldScheduleRestore(RestoreClipboardAfterPaste, previousSnapshot))
            {
                ScheduleClipboardRestore(previousSnapshot!, writtenSeq);
            }
        }
        else if (decision.ShouldWriteClipboard)
        {
            _ = await _clipboard.SetTextAsync(output, excludeFromHistory: true, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        await _uiDispatcher.InvokeAsync(() =>
        {
            if (OwnsPill(processingRunId))
            {
                PillState = PillIndicatorState.Completed(decision.PillStatusText);
            }
        }, CancellationToken.None).ConfigureAwait(false);
    }

    private void ScheduleClipboardRestore(ClipboardSnapshot previousSnapshot, uint writtenSequenceNumber)
    {
        if (_disposed)
        {
            return;
        }

        _ = RunClipboardRestoreAsync(previousSnapshot, writtenSequenceNumber);
    }

    private async Task RunClipboardRestoreAsync(ClipboardSnapshot previousSnapshot, uint writtenSequenceNumber)
    {
        try
        {
            _ = await ClipboardRestorePolicy.RestoreIfUnchangedAsync(
                _clipboard,
                previousSnapshot,
                writtenSequenceNumber,
                restoreClipboardSetting: true,
                timeProvider: _timeProvider,
                cancellationToken: _disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }
}
