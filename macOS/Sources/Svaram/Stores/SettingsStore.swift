import Foundation
import SwiftUI
import Combine

/// SettingsStore manages user preferences, hotkey options, output modes, and custom prompts.
/// Dead keys (skipPolishing, showDailyPricing, customModelId, useCustomModelId, selectedModelId, usdToInrRate, selectedCurrency)
/// are excluded from persistence per MAC-02.
@MainActor
public final class SettingsStore: ObservableObject {
    private let defaults: UserDefaults

    @Published public var selectedMode: OutputMode {
        didSet {
            defaults.set(selectedMode.rawValue, forKey: "svara.selectedMode")
            onModeChanged?(selectedMode)
        }
    }

    @Published public var promptStructurePreset: PromptStructurePreset {
        didSet {
            defaults.set(promptStructurePreset.rawValue, forKey: "svara.promptStructurePreset")
            if promptStructurePreset != .customTemplate {
                draftInstructionText = instruction(for: editingMode)
            }
        }
    }

    @Published public var selectedHotkey: HotkeyOption {
        didSet {
            defaults.set(selectedHotkey.rawValue, forKey: "svara.selectedHotkey")
            onHotkeyChanged?(selectedHotkey)
        }
    }

    @Published public var autoPasteIntoActiveApp: Bool {
        didSet {
            defaults.set(autoPasteIntoActiveApp, forKey: "svara.autoPaste")
        }
    }

    @Published public var isOnboardingDismissed: Bool {
        didSet {
            defaults.set(isOnboardingDismissed, forKey: "svara.onboardingDismissed")
        }
    }

    @Published public var isSmartContextualPolishingEnabled: Bool {
        didSet {
            defaults.set(isSmartContextualPolishingEnabled, forKey: "svara.isSmartContextualPolishingEnabled")
        }
    }

    public var shouldShowOutputStyleControls: Bool {
        return !isSmartContextualPolishingEnabled
    }

    @Published public var restoreClipboardAfterPaste: Bool {
        didSet {
            defaults.set(restoreClipboardAfterPaste, forKey: "svara.restoreClipboard")
        }
    }

    @Published public var showFloatingPill: Bool {
        didSet {
            defaults.set(showFloatingPill, forKey: "svara.showFloatingPill")
            onFloatingPillVisibilityChanged?(showFloatingPill)
        }
    }

    @Published public var showDailyStatistics: Bool {
        didSet {
            defaults.set(showDailyStatistics, forKey: "svara.showDailyStatistics")
        }
    }

    @Published public var historyRetention: HistoryRetentionOption {
        didSet {
            defaults.set(historyRetention.rawValue, forKey: "svara.historyRetention")
            onRetentionChanged?(historyRetention)
        }
    }

    @Published public var customPrompts: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(customPrompts) {
                defaults.set(data, forKey: "svara.customPrompts")
            }
        }
    }

    @Published public var selectedModePresets: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(selectedModePresets) {
                defaults.set(data, forKey: "svara.selectedModePresets")
            }
        }
    }

    // UI state for Settings tab & prompts editor
    @Published public var selectedTab: HubTab = .history
    @Published public var editingMode: OutputMode = .structuredPrompt
    @Published public var draftInstructionText: String = ""
    @Published public var isModelListExpanded: Bool = false
    @Published public var isStylePresetsExpanded: Bool = false
    @Published public var isPromptEditorExpanded: Bool = false
    @Published public var isShortcutSettingsExpanded: Bool = false

    // Callbacks
    public var onModeChanged: ((OutputMode) -> Void)?
    public var onHotkeyChanged: ((HotkeyOption) -> Void)?
    public var onRetentionChanged: ((HistoryRetentionOption) -> Void)?
    public var onFloatingPillVisibilityChanged: ((Bool) -> Void)?

    public init(userDefaults: UserDefaults = .standard) {
        self.defaults = userDefaults

        if let modeRaw = defaults.string(forKey: "svara.selectedMode"),
           let mode = OutputMode(rawValue: modeRaw) {
            self.selectedMode = mode
        } else {
            self.selectedMode = .smartContextual
        }

        if let presetRaw = defaults.string(forKey: "svara.promptStructurePreset"),
           let preset = PromptStructurePreset(rawValue: presetRaw) {
            self.promptStructurePreset = preset
        } else {
            self.promptStructurePreset = .standardSpec
        }

        if let hkRaw = defaults.string(forKey: "svara.selectedHotkey"),
           let hk = HotkeyOption(rawValue: hkRaw) {
            self.selectedHotkey = hk
        } else {
            self.selectedHotkey = .rightOption
        }

        if defaults.object(forKey: "svara.autoPaste") == nil {
            self.autoPasteIntoActiveApp = true
        } else {
            self.autoPasteIntoActiveApp = defaults.bool(forKey: "svara.autoPaste")
        }

        if defaults.object(forKey: "svara.isSmartContextualPolishingEnabled") == nil {
            self.isSmartContextualPolishingEnabled = true
        } else {
            self.isSmartContextualPolishingEnabled = defaults.bool(forKey: "svara.isSmartContextualPolishingEnabled")
        }

        if defaults.object(forKey: "svara.restoreClipboard") == nil {
            // BUG-11: Restore clipboard defaults to true
            self.restoreClipboardAfterPaste = true
        } else {
            self.restoreClipboardAfterPaste = defaults.bool(forKey: "svara.restoreClipboard")
        }
        self.isOnboardingDismissed = defaults.bool(forKey: "svara.onboardingDismissed")

        if defaults.object(forKey: "svara.showFloatingPill") == nil {
            self.showFloatingPill = true
        } else {
            self.showFloatingPill = defaults.bool(forKey: "svara.showFloatingPill")
        }

        if defaults.object(forKey: "svara.showDailyStatistics") == nil {
            self.showDailyStatistics = true
        } else {
            self.showDailyStatistics = defaults.bool(forKey: "svara.showDailyStatistics")
        }

        if let retRaw = defaults.string(forKey: "svara.historyRetention"),
           let ret = HistoryRetentionOption(rawValue: retRaw) {
            self.historyRetention = ret
        } else {
            self.historyRetention = .sevenDays
        }

        if let data = defaults.data(forKey: "svara.customPrompts"),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.customPrompts = decoded
        }

        if let data = defaults.data(forKey: "svara.selectedModePresets"),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.selectedModePresets = decoded
        }

        self.draftInstructionText = instruction(for: .structuredPrompt)
    }

    public func selectedPresetId(for mode: OutputMode) -> String {
        if let explicit = selectedModePresets[mode.rawValue] {
            return explicit
        }
        if mode == .structuredPrompt {
            return promptStructurePreset.rawValue
        }
        return ModeStylePreset.presets(for: mode).first?.id ?? "default"
    }

    public func activePreset(for mode: OutputMode) -> ModeStylePreset? {
        let presetId = selectedPresetId(for: mode)
        let presets = ModeStylePreset.presets(for: mode)
        return presets.first(where: { $0.id == presetId }) ?? presets.first
    }

    public func setPreset(_ presetId: String, for mode: OutputMode) {
        selectedModePresets[mode.rawValue] = presetId
        if mode == .structuredPrompt, let p = PromptStructurePreset(rawValue: presetId) {
            self.promptStructurePreset = p
        }
        self.editingMode = mode
        self.draftInstructionText = instruction(for: mode)
    }

    public func instruction(for mode: OutputMode) -> String {
        let activePresetId = selectedPresetId(for: mode)

        if activePresetId == "custom_template" {
            if let custom = customPrompts[mode.rawValue],
               !custom.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                return custom
            }
        }

        let presets = ModeStylePreset.presets(for: mode)
        if let found = presets.first(where: { $0.id == activePresetId }) {
            return found.systemInstruction
        }

        if let custom = customPrompts[mode.rawValue], !custom.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return custom
        }

        return mode.defaultSystemInstruction
    }

    public func setInstruction(_ text: String, for mode: OutputMode) {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return }
        customPrompts[mode.rawValue] = trimmed

        let presets = ModeStylePreset.presets(for: mode)
        let activePresetId = selectedPresetId(for: mode)
        let matchesActive = presets.first(where: { $0.id == activePresetId })?.systemInstruction == trimmed

        if !matchesActive {
            setPreset("custom_template", for: mode)
        }
    }

    public func resetInstruction(for mode: OutputMode) {
        customPrompts.removeValue(forKey: mode.rawValue)
        let defaultPresetId = ModeStylePreset.presets(for: mode).first?.id ?? "default"
        setPreset(defaultPresetId, for: mode)
        draftInstructionText = instruction(for: mode)
    }
}
