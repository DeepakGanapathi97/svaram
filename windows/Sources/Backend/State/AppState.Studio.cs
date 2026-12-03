using Svaram.AI;
using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double StudioDraftCopiedResetSeconds = 1.6; // macOS: AppState+Studio.copyStudioDraft 1_600_000_000 ns
    private const double QuickFormatErrorPillResetSeconds = 3.5; // macOS: AppState+Transforms.performQuickFormat schedulePillReset(after: 3.5)

    /// <summary>
    /// Occurs whenever a programmatic Studio action (dictation or recent insert, Format, or Clear) edits
    /// <see cref="StudioDraft"/>, providing the exact UTF-16 range replacement so the editor can apply it
    /// through its native undo stack.
    /// </summary>
    public event EventHandler<StudioTextEditOperation>? StudioTextEditRequested;

    /// <summary>Writes the Studio draft to disk immediately.</summary>
    // macOS: AppState+Studio.flushStudioDraft
    public void FlushStudioDraft() =>
        _ = FlushStudioDraftInternalAsync(CancellationToken.None);

    /// <summary>Clears Studio's draft and selection and emits an explicit Clear edit operation when non-empty.</summary>
    // macOS: AppState+Studio.clearStudioDraft
    public void ClearStudioDraft()
    {
        if (_disposed)
        {
            return;
        }

        string before = StudioDraft;
        StudioDraft = string.Empty;
        StudioSelection = null;

        if (before.Length > 0)
        {
            RaiseStudioTextEdit(new StudioTextEditOperation(
                Kind: StudioTextEditKind.Clear,
                RangeLocation: 0,
                RangeLength: before.Length,
                ReplacementText: string.Empty,
                SelectionLocation: 0,
                SelectionLength: 0));
        }
    }

    /// <summary>Copies the trimmed Studio draft to the clipboard and briefly sets <see cref="StudioDraftCopied"/>.</summary>
    // macOS: AppState+Studio.copyStudioDraft
    public void CopyStudioDraft() =>
        _ = CopyStudioDraftInternalAsync(observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Asynchronously copies the trimmed Studio draft to the clipboard and briefly sets <see cref="StudioDraftCopied"/>.</summary>
    public Task CopyStudioDraftAsync(CancellationToken cancellationToken = default) =>
        CopyStudioDraftInternalAsync(observeCallerCancellation: true, cancellationToken);

    /// <summary>Starts, cancels pending permission for, or finishes a dictation targeted to Studio's draft.</summary>
    // macOS: AppState+Studio.toggleStudioDictation
    public void ToggleStudioDictation() =>
        _ = ToggleStudioDictationInternalAsync(CancellationToken.None);

    /// <summary>Asynchronously starts, cancels pending permission for, or finishes a dictation targeted to Studio's draft.</summary>
    public Task ToggleStudioDictationAsync(CancellationToken cancellationToken = default) =>
        ToggleStudioDictationInternalAsync(cancellationToken);

    /// <summary>Formats the active selection, or the whole Studio draft when nothing is selected, using the active mode.</summary>
    // macOS: AppState+Studio.formatStudioDraft
    public void FormatStudioDraft() =>
        _ = FormatStudioDraftInternalAsync(observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Asynchronously formats the active selection, or the whole Studio draft when nothing is selected, using the active mode.</summary>
    public Task FormatStudioDraftAsync(CancellationToken cancellationToken = default) =>
        FormatStudioDraftInternalAsync(observeCallerCancellation: true, cancellationToken);

    /// <summary>Formats <see cref="QuickComposeText"/> with the active mode, saves a transcript card, clears input, and copies output.</summary>
    // macOS: AppState+Transforms.createCardFromQuickText
    public void CreateCardFromQuickText() =>
        _ = CreateCardFromQuickTextInternalAsync(observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Asynchronously formats <see cref="QuickComposeText"/> with the active mode, saves a transcript card, clears input, and copies output.</summary>
    public Task CreateCardFromQuickTextAsync(CancellationToken cancellationToken = default) =>
        CreateCardFromQuickTextInternalAsync(observeCallerCancellation: true, cancellationToken);

    internal void InsertIntoStudioDraftCore(string text)
    {
        if (_disposed)
        {
            return;
        }

        string before = StudioDraft;
        (int Location, int Length)? selection = StudioSelection;
        (string after, int cursor) = StudioDraftEditor.Insert(text, before, selection);

        (int replaceLoc, int replaceLen, string replaceText) = ComputeInsertEditSpan(before, after, selection);

        StudioDraft = after;
        StudioSelection = (cursor, 0);

        RaiseStudioTextEdit(new StudioTextEditOperation(
            Kind: StudioTextEditKind.Insert,
            RangeLocation: replaceLoc,
            RangeLength: replaceLen,
            ReplacementText: replaceText,
            SelectionLocation: cursor,
            SelectionLength: 0));
    }

    internal async Task PerformQuickFormatAsync(
        string raw,
        ActiveAppContext context,
        Action<string, Guid> onFormatted,
        bool observeCallerCancellation,
        CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        CancellationTokenSource runCts;
        using (_transformLock.EnterScope())
        {
            if (_disposed || _isQuickTransforming)
            {
                return;
            }

            _isQuickTransforming = true;
            runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _quickFormatCts = runCts;
        }

        NotifyQuickTransformChanged();

        OutputMode mode = SelectedMode;
        string customInst = Instruction(mode);
        IReadOnlyList<string> terms = DictionaryTerms;
        ActiveAppContext currentContext = context;
        ActiveAppContext composeContext = NormalizeContextForCompose(currentContext);
        DateTimeOffset startClock = _timeProvider.GetUtcNow();

        try
        {
            string rawOut;
            GeminiUsageMetadata? smartUsage = null;
            string? quickActionTag = mode.GetTitle();

            if (mode == OutputMode.Direct)
            {
                rawOut = raw;
            }
            else
            {
                (rawOut, string? resolvedTag, smartUsage) = await ExecuteTextTransformAsync(
                    sourceText: raw,
                    mode: mode,
                    composeContext: composeContext,
                    customInstruction: customInst,
                    dictionaryTerms: terms,
                    cancellationToken: runCts.Token).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(resolvedTag))
                {
                    quickActionTag = resolvedTag;
                }
            }

            runCts.Token.ThrowIfCancellationRequested();

            string cleanedOut = OutputCleanup.SanitizeFinalOutput(
                raw: rawOut,
                mode: mode,
                appContext: currentContext,
                customInstruction: customInst,
                spokenOrSourceText: raw,
                dictionaryTerms: terms);
            string finalOut = string.IsNullOrEmpty(cleanedOut) ? raw : cleanedOut;

            int latencyMs = ElapsedMs(startClock);
            bool isPol = mode != OutputMode.Direct;
            (int inToks, int outToks, double estCost) = ComputeQuickFormatMetrics(raw, finalOut, isPol, smartUsage);

            DictationRecord rec = DictationRecord.Create(
                durationSeconds: 0,
                activeMode: mode,
                modelId: GeminiModelInfo.TranscriptionModelId,
                targetAppName: string.IsNullOrEmpty(currentContext.AppName) ? "Svaram Studio" : currentContext.AppName,
                originalTranscript: raw,
                structuredOutput: finalOut,
                latencyMs: latencyMs,
                actionTag: quickActionTag,
                targetBundleId: currentContext.BundleId,
                targetAppCategory: currentContext.EffectiveCategory,
                windowTitle: currentContext.WindowTitle,
                documentName: currentContext.DocumentName,
                promptTokens: isPol ? inToks : null,
                candidateTokens: isPol ? outToks : null,
                estimatedCostUsd: isPol ? estCost : null,
                timeProvider: _timeProvider);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested)
                {
                    return;
                }

                PrependHistory(rec);
                onFormatted(finalOut, rec.Id);

                if (isPol)
                {
                    RecordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.CountWords(finalOut),
                        isPolished: true,
                        modelStt: GeminiModelInfo.TranscriptionModelId,
                        modelRewriter: GeminiModelInfo.RewritingModelId,
                        estimatedCostUsd: estCost);
                }
            }, CancellationToken.None).ConfigureAwait(false);

            EmitLog("quick_format_completed", durationMs: latencyMs, wordCount: GeminiPricingEstimator.CountWords(finalOut));
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested)
            {
                return;
            }

            int? statusCode = (ex as GeminiServiceException)?.HttpStatusCode;
            EmitLog("quick_format_failed", durationMs: ElapsedMs(startClock), statusCode: statusCode);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed && !runCts.IsCancellationRequested)
                {
                    PillState = PillIndicatorState.Error(ex.Message);
                    SchedulePillReset(TimeSpan.FromSeconds(QuickFormatErrorPillResetSeconds));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            using (_transformLock.EnterScope())
            {
                _isQuickTransforming = false;
                if (ReferenceEquals(_quickFormatCts, runCts))
                {
                    _quickFormatCts = null;
                }
            }

            runCts.Dispose();
            await InvokeUiResetQuickTransformingAsync().ConfigureAwait(false);
        }
    }

    private static (int InputTokens, int OutputTokens, double EstimatedCostUsd) ComputeQuickFormatMetrics(
        string raw,
        string finalOut,
        bool isPolished,
        GeminiUsageMetadata? smartUsage)
    {
        if (!isPolished)
        {
            return (0, 0, 0.0);
        }

        int inToks = (smartUsage?.PromptTokenCount ?? 0) > 0
            ? smartUsage!.PromptTokenCount
            : GeminiPricingEstimator.EstimateTextTokens(raw) + 120;
        int outToks = (smartUsage?.CandidatesTokenCount ?? 0) > 0
            ? Math.Max(1, smartUsage!.BillableOutputTokenCount)
            : GeminiPricingEstimator.EstimateTextTokens(finalOut) + 64;
        double estCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: inToks,
            actualCandidateTokens: outToks,
            audioDurationSeconds: 0,
            inputTokens: inToks,
            outputTokens: outToks);
        return (inToks, outToks, estCost);
    }

    private static (int RangeLocation, int RangeLength, string ReplacementText) ComputeInsertEditSpan(
        string before,
        string after,
        (int Location, int Length)? selection)
    {
        if (selection is { } sel
            && sel.Location >= 0
            && sel.Length >= 0
            && sel.Location <= before.Length
            && sel.Length <= before.Length - sel.Location)
        {
            int suffixLength = before.Length - (sel.Location + sel.Length);
            int insertedLength = Math.Max(0, after.Length - sel.Location - suffixLength);
            string piece = after.Substring(sel.Location, insertedLength);
            return (sel.Location, sel.Length, piece);
        }

        if (before.Length == 0)
        {
            return (0, 0, after);
        }

        string trimmedBefore = before.Trim();
        if (trimmedBefore.Length > 0 && string.Equals(before, trimmedBefore, StringComparison.Ordinal))
        {
            return (before.Length, 0, after[before.Length..]);
        }

        return (0, before.Length, after);
    }

    private static (int Location, int Length) ResolveFormatRange(string draft, (int Location, int Length)? selection)
    {
        if (selection is { } sel
            && sel.Location >= 0
            && sel.Length > 0
            && sel.Location <= draft.Length
            && sel.Length <= draft.Length - sel.Location)
        {
            return (sel.Location, sel.Length);
        }

        return (0, draft.Length);
    }

    private Task CreateCardFromQuickTextInternalAsync(bool observeCallerCancellation, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        string raw = QuickComposeText.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return Task.CompletedTask;
        }

        // Windows: EmptyWindowsContext has AppName="" so compose sends "Windows" and the record's TargetAppName falls back to "Svaram Studio".
        ActiveAppContext quickContext = (string.Equals(ActiveContext.AppName, "Svaram", StringComparison.Ordinal)
            || string.IsNullOrEmpty(ActiveContext.AppName)
            || ActiveContext == ActiveAppContext.Empty)
            ? EmptyWindowsContext
            : ActiveContext;

        return PerformQuickFormatAsync(
            raw: raw,
            context: quickContext,
            onFormatted: (formatted, recordId) =>
            {
                QuickComposeText = string.Empty;
                _ = CopyTextInternalAsync(formatted, recordId, observeCallerCancellation: false, CancellationToken.None);
            },
            observeCallerCancellation: observeCallerCancellation,
            cancellationToken: cancellationToken);
    }

    private async Task FlushStudioDraftInternalAsync(CancellationToken cancellationToken)
    {
        try
        {
            await FlushStudioDraftAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    private async Task CopyStudioDraftInternalAsync(bool observeCallerCancellation, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        string text = StudioDraft.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        try
        {
            Task<uint> writeTask = _clipboard.SetTextAsync(text, excludeFromHistory: true, linkedCts.Token);
            ScheduleStudioDraftCopiedReset();
            _ = await writeTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
        }
    }

    private void ScheduleStudioDraftCopiedReset()
    {
        CancellationTokenSource? previous;
        CancellationTokenSource next = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        CancellationToken token = next.Token;

        using (_transformLock.EnterScope())
        {
            if (_disposed)
            {
                next.Dispose();
                return;
            }

            previous = _studioCopiedResetCts;
            _studioCopiedResetCts = next;
            _studioDraftCopied = true;
        }

        CancelAndDispose(ref previous);
        OnPropertyChanged(nameof(StudioDraftCopied));
        _ = RunStudioCopiedResetTimerAsync(next, token);
    }

    private async Task RunStudioCopiedResetTimerAsync(CancellationTokenSource cts, CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(StudioDraftCopiedResetSeconds), _timeProvider, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                bool cleared = false;
                using (_transformLock.EnterScope())
                {
                    if (!token.IsCancellationRequested && ReferenceEquals(_studioCopiedResetCts, cts) && _studioDraftCopied)
                    {
                        _studioDraftCopied = false;
                        _studioCopiedResetCts = null;
                        cleared = true;
                    }
                }

                if (cleared)
                {
                    OnPropertyChanged(nameof(StudioDraftCopied));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            using (_transformLock.EnterScope())
            {
                if (ReferenceEquals(_studioCopiedResetCts, cts))
                {
                    _studioCopiedResetCts = null;
                }
            }

            cts.Dispose();
        }
    }

    private Task ToggleStudioDictationInternalAsync(CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_audioCapture.IsRecording)
        {
            return FinishVoiceSessionAsync(cancellationToken);
        }

        if (_micPermissionTask is not null || _isStartingSession)
        {
            CancelVoiceSession();
            return Task.CompletedTask;
        }

        return StartVoiceSessionAsync(locked: true, target: DictationTarget.Studio, cancellationToken);
    }

    private Task FormatStudioDraftInternalAsync(bool observeCallerCancellation, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();

        string snapshot = StudioDraft;
        (int loc, int len) = ResolveFormatRange(snapshot, StudioSelection);
        string raw = snapshot.Substring(loc, len);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Task.CompletedTask;
        }

        return PerformQuickFormatAsync(
            raw: raw,
            context: ActiveAppContext.Studio,
            onFormatted: (formatted, _) =>
            {
                if (string.Equals(StudioDraft, snapshot, StringComparison.Ordinal))
                {
                    string updated = string.Concat(snapshot.AsSpan(0, loc), formatted, snapshot.AsSpan(loc + len));
                    int cursor = loc + formatted.Length;
                    StudioDraft = updated;
                    StudioSelection = (cursor, 0);

                    RaiseStudioTextEdit(new StudioTextEditOperation(
                        Kind: StudioTextEditKind.FormatReplace,
                        RangeLocation: loc,
                        RangeLength: len,
                        ReplacementText: formatted,
                        SelectionLocation: cursor,
                        SelectionLength: 0));
                }
                else
                {
                    StudioSelection = null;
                    InsertIntoStudioDraftCore(formatted);
                }
            },
            observeCallerCancellation: observeCallerCancellation,
            cancellationToken: cancellationToken);
    }

    private void NotifyQuickTransformChanged()
    {
        OnPropertyChanged(nameof(IsQuickTransforming));
        FormatStudioDraftCommand.NotifyCanExecuteChanged();
        CreateCardFromQuickTextCommand.NotifyCanExecuteChanged();
    }

    private Task InvokeUiResetQuickTransformingAsync()
    {
        if (_disposed)
        {
            NotifyQuickTransformChanged();
            return Task.CompletedTask;
        }

        return _uiDispatcher.InvokeAsync(NotifyQuickTransformChanged, CancellationToken.None);
    }

    private void RaiseStudioTextEdit(StudioTextEditOperation operation) =>
        StudioTextEditRequested?.Invoke(this, operation);
}
