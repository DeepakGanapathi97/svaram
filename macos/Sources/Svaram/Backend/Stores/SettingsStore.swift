import Foundation
import SvaramModels

/// Prompt preset selection, custom instruction storage, and deprecated UserDefaults cleanup.
public enum SettingsStore {
    public static func purgeDeprecatedKeys(in defaults: UserDefaults) {
        let deprecatedKeys = [
            "svara.apiKey",
            "svaram.apiKey",
            "geminiflow.apiKey",
            "svara.skipPolishing",
            "svara.enableDynamicPersona",
            "svara.includeCursorContext",
            "svara.customModelId",
            "svara.useCustomModelId",
            "svara.isSmartContextualPolishingEnabled"
        ]
        for key in deprecatedKeys {
            defaults.removeObject(forKey: key)
        }
    }

    public static func selectedPresetId(
        for mode: OutputMode,
        selectedModePresets: [String: String],
        promptStructurePreset: PromptStructurePreset
    ) -> String {
        if let explicit = selectedModePresets[mode.rawValue] {
            return explicit
        }
        if mode == .structuredPrompt {
            return promptStructurePreset.rawValue
        }
        return ModeStylePreset.presets(for: mode).first?.id ?? "default"
    }

    public static func activePreset(
        for mode: OutputMode,
        selectedModePresets: [String: String],
        promptStructurePreset: PromptStructurePreset
    ) -> ModeStylePreset? {
        let presetId = selectedPresetId(
            for: mode,
            selectedModePresets: selectedModePresets,
            promptStructurePreset: promptStructurePreset
        )
        let presets = ModeStylePreset.presets(for: mode)
        return presets.first(where: { $0.id == presetId }) ?? presets.first
    }

    public static func resolvedInstruction(
        for mode: OutputMode,
        selectedModePresets: [String: String],
        promptStructurePreset: PromptStructurePreset,
        customPrompts: [String: String]
    ) -> String {
        let activePresetId = selectedPresetId(
            for: mode,
            selectedModePresets: selectedModePresets,
            promptStructurePreset: promptStructurePreset
        )

        if activePresetId == "custom_template",
           let custom = customPrompts[mode.rawValue]?.trimmingCharacters(in: .whitespacesAndNewlines),
           !custom.isEmpty {
            return custom
        }

        let presets = ModeStylePreset.presets(for: mode)
        if let found = presets.first(where: { $0.id == activePresetId }) {
            return found.systemInstruction
        }

        if let custom = customPrompts[mode.rawValue]?.trimmingCharacters(in: .whitespacesAndNewlines),
           !custom.isEmpty {
            return custom
        }

        return mode.defaultSystemInstruction
    }
}
