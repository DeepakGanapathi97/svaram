import Foundation
import SvaramModels
import SvaramStores

extension AppState {
    // MARK: - Studio draft persistence

    internal func loadStudioDraft() {
        isLoadingStudioDraft = true
        studioDraft = StudioDraftStore.load(from: StudioDraftStore.draftFileURL(customStorageDirectory: customStorageDirectory))
        isLoadingStudioDraft = false
    }

    internal func scheduleStudioDraftSave() {
        studioDraftSaveTask?.cancel()
        studioDraftSaveTask = Task { @MainActor [weak self] in
            try? await Task.sleep(nanoseconds: 400_000_000)
            guard let self = self, !Task.isCancelled else { return }
            self.flushStudioDraft()
        }
    }

    /// Writes the draft to disk now (also called when the app quits).
    public func flushStudioDraft() {
        studioDraftSaveTask?.cancel()
        studioDraftSaveTask = nil
        StudioDraftStore.save(studioDraft, to: StudioDraftStore.draftFileURL(customStorageDirectory: customStorageDirectory))
    }

    public func clearStudioDraft() {
        studioDraft = ""
        studioSelection = nil
    }

    /// Copies the whole draft to the clipboard and briefly reports it as copied.
    public func copyStudioDraft() {
        let text = studioDraft.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else { return }
        accessibilityBridge.writeTextToClipboard(text)
        studioDraftCopied = true
        studioCopiedResetTask?.cancel()
        studioCopiedResetTask = Task { @MainActor [weak self] in
            try? await Task.sleep(nanoseconds: 1_600_000_000)
            guard !Task.isCancelled else { return }
            self?.studioDraftCopied = false
        }
    }

    // MARK: - Studio dictation

    /// Starts or finishes a dictation into Studio's draft.
    public func toggleStudioDictation() {
        if audioService.isRecording {
            finishVoiceSession()
        } else if micPermissionTask != nil {
            cancelVoiceSession()
        } else {
            startVoiceSession(locked: true, target: .studio)
        }
    }

    /// Inserts text at the editor's cursor (replacing a selection), or appends it as a new paragraph.
    public func insertIntoStudioDraft(_ text: String) {
        let result = StudioDraftEditor.insert(text, into: studioDraft, selection: studioSelection)
        studioDraft = result.draft
        studioSelection = NSRange(location: result.cursor, length: 0)
    }

    // MARK: - Format without speaking

    /// Formats the selected text, or the whole draft when nothing is selected, with the current mode,
    /// and replaces it in place. If the draft changed while formatting, the result is appended instead.
    public func formatStudioDraft() {
        let ns = studioDraft as NSString
        let range: NSRange
        if let selection = studioSelection, selection.length > 0, NSMaxRange(selection) <= ns.length {
            range = selection
        } else {
            range = NSRange(location: 0, length: ns.length)
        }
        let raw = ns.substring(with: range)
        guard !raw.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        let snapshot = studioDraft
        performQuickFormat(raw: raw, context: .studio) { [weak self] formatted, _ in
            guard let self = self else { return }
            if self.studioDraft == snapshot {
                self.studioDraft = (snapshot as NSString).replacingCharacters(in: range, with: formatted)
                self.studioSelection = NSRange(location: range.location + (formatted as NSString).length, length: 0)
            } else {
                self.studioSelection = nil
                self.insertIntoStudioDraft(formatted)
            }
        }
    }
}
