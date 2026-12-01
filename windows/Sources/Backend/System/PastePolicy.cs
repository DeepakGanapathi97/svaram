using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Pure decision tree determining whether dictated output inserts into Studio, pastes, or copies to the clipboard.</summary>
// macOS: AppState+VoiceSession.deliverOutput
public static class PastePolicy
{
    /// <summary>Determines whether <paramref name="targetContext"/> represents the Svaram application itself.</summary>
    public static bool IsOwnApplication(ActiveAppContext? targetContext, int ownProcessId)
    {
        if (targetContext is null)
        {
            return false;
        }

        if (ownProcessId > 0 && targetContext.ProcessIdentifier == ownProcessId)
        {
            return true;
        }

        if (string.Equals(targetContext.BundleId, "com.deepakganapathi.svaram", StringComparison.OrdinalIgnoreCase)
            || string.Equals(targetContext.BundleId, "com.deepakganapathi.svaram.exe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(targetContext.BundleId, "svaram.exe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(targetContext.BundleId, ActiveAppContext.Studio.BundleId, StringComparison.Ordinal))
        {
            return true;
        }

        return string.Equals(targetContext.AppName, "Svaram", StringComparison.Ordinal);
    }

    /// <summary>Resolves the dictation target once when a voice session starts.</summary>
    // macOS: AppState.startVoiceSession
    public static DictationTarget ResolveDictationTarget(
        bool isOwnAppFrontmost,
        HubTab selectedTab,
        DictationTarget? explicitTarget = null) =>
        explicitTarget ?? (isOwnAppFrontmost && selectedTab == HubTab.Studio ? DictationTarget.Studio : DictationTarget.External);

    /// <summary>Evaluates the delivery outcome and floating pill status text from the captured target, window, tab, and setting inputs.</summary>
    public static PastePolicyDecision Evaluate(
        DictationTarget dictationTarget,
        ActiveAppContext? targetContext,
        int ownProcessId,
        bool ownWindowFocusedWithTextField,
        HubTab selectedTab,
        bool autoPaste,
        bool targetElevated,
        bool foregroundMatchesTarget,
        OutputMode mode = OutputMode.SmartContextual,
        string? displayStatus = null,
        string? actionTag = null)
    {
        if (dictationTarget == DictationTarget.Studio)
        {
            string trimmedTag = (actionTag ?? string.Empty).Trim();
            string studioStatus = mode == OutputMode.SmartContextual && trimmedTag.Length > 0
                ? SystemStrings.FormatAddedAsTag(trimmedTag)
                : SystemStrings.AddedToStudio;
            return new PastePolicyDecision(PasteOutcome.InsertIntoStudio, studioStatus);
        }

        string completedStatus = !string.IsNullOrWhiteSpace(displayStatus)
            ? displayStatus
            : mode.GetCompletedStatusText();

        if (IsOwnApplication(targetContext, ownProcessId))
        {
            bool canSelfPasteIntoOwnField = ownWindowFocusedWithTextField && selectedTab != HubTab.Transcripts;
            if (!canSelfPasteIntoOwnField)
            {
                return new PastePolicyDecision(PasteOutcome.CopyOnlyOwnApp, completedStatus);
            }

            return autoPaste
                ? new PastePolicyDecision(PasteOutcome.PasteIntoOwnField, completedStatus)
                : new PastePolicyDecision(PasteOutcome.CopyOnlyAutoPasteOff, completedStatus);
        }

        if (!autoPaste)
        {
            return new PastePolicyDecision(PasteOutcome.CopyOnlyAutoPasteOff, completedStatus);
        }

        if (targetElevated)
        {
            return new PastePolicyDecision(PasteOutcome.CopyOnlyElevated, SystemStrings.CopiedElevatedTarget);
        }

        if (!foregroundMatchesTarget)
        {
            return new PastePolicyDecision(PasteOutcome.CopyOnlyFocusLost, SystemStrings.CopiedFocusLost);
        }

        return new PastePolicyDecision(PasteOutcome.Paste, completedStatus);
    }
}
