import Foundation
import SvaramModels

extension AppState {
    public var isUsingCustomHotkey: Bool {
        customHotkey != nil
    }

    public var activeHotkeyDisplayName: String {
        customHotkey?.displayName ?? selectedHotkey.displayName
    }

    public var activeHotkeyPillBadge: String {
        customHotkey?.pillBadge ?? selectedHotkey.pillBadge
    }

    public var activeHotkeyKeyCapLabels: [String] {
        if let customHotkey {
            return customHotkey.keyCapLabels
        }
        return [selectedHotkey.pillBadge]
    }

    public func selectPresetHotkey(_ preset: HotkeyOption) {
        cancelShortcutRecording()
        shortcutRecordingError = nil
        selectedHotkey = preset
        customHotkey = nil
    }

    public func clearCustomHotkey() {
        cancelShortcutRecording()
        shortcutRecordingError = nil
        customHotkey = nil
    }

    public func beginShortcutRecording() {
        shortcutSavedFeedbackTask?.cancel()
        shortcutSavedFeedbackTask = nil
        shortcutSavedFeedback = false
        shortcutRecordingError = nil
        shortcutRecordingLiveKeys = []
        isRecordingShortcut = true
        hotkeyService.beginShortcutCapture { [weak self] keysDown, isRelease in
            self?.handleCapturedShortcutEvent(keysDown: keysDown, isRelease: isRelease)
        }
    }

    public func cancelShortcutRecording() {
        isRecordingShortcut = false
        shortcutRecordingLiveKeys = []
        shortcutRecordingError = nil
        hotkeyService.endShortcutCapture()
    }

    @discardableResult
    public func applyRecordedShortcut(keyCodes: [UInt16]) -> Bool {
        cancelShortcutRecording()
        let result = CustomHotkeyValidator.validate(keyCodes)
        guard result.isValid else {
            shortcutRecordingError = result.errorMessage ?? "Choose a different key or combination."
            return false
        }

        shortcutRecordingError = nil
        if let preset = result.matchingPreset {
            selectedHotkey = preset
            customHotkey = nil
        } else if let binding = CustomHotkeyBinding(keyCodes: keyCodes) {
            customHotkey = binding
        }

        triggerShortcutSavedFeedback()
        return true
    }

    internal func handleCapturedShortcutEvent(keysDown: [UInt16], isRelease: Bool) {
        guard isRecordingShortcut else { return }

        if !isRelease && keysDown == [HotkeyKeyCatalog.escape] {
            cancelShortcutRecording()
            return
        }

        if !isRelease {
            shortcutRecordingLiveKeys = keysDown.map(HotkeyKeyCatalog.keyCapLabel(for:))
            return
        }

        if !keysDown.isEmpty {
            _ = applyRecordedShortcut(keyCodes: keysDown)
        }
    }

    private func triggerShortcutSavedFeedback() {
        shortcutSavedFeedbackTask?.cancel()
        shortcutSavedFeedback = true
        shortcutSavedFeedbackTask = Task { @MainActor [weak self] in
            try? await Task.sleep(nanoseconds: 1_800_000_000)
            guard let self, !Task.isCancelled else { return }
            self.shortcutSavedFeedback = false
        }
    }
}
