using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Resolves active style presets and custom system instructions for each output mode.</summary>
public static class SettingsResolver
{
    // macOS: SettingsStore.resolvedInstruction "custom_template"
    private const string CustomTemplateId = "custom_template";

    /// <summary>Returns the active preset identifier for the given output mode and stored preferences.</summary>
    // macOS: SettingsStore.selectedPresetId
    public static string SelectedPresetId(
        OutputMode mode,
        IReadOnlyDictionary<string, string> selectedModePresets,
        PromptStructurePreset promptStructurePreset)
    {
        ArgumentNullException.ThrowIfNull(selectedModePresets);

        if (selectedModePresets.TryGetValue(mode.ToRawValue(), out string? explicitId) && explicitId is not null)
        {
            return explicitId;
        }

        if (mode == OutputMode.StructuredPrompt)
        {
            return promptStructurePreset.ToRawValue();
        }

        return ModeStylePreset.PresetsFor(mode)[0].Id;
    }

    /// <summary>Returns the resolved style preset metadata for the given output mode.</summary>
    // macOS: SettingsStore.activePreset
    public static ModeStylePreset ActivePreset(
        OutputMode mode,
        IReadOnlyDictionary<string, string> selectedModePresets,
        PromptStructurePreset promptStructurePreset)
    {
        string presetId = SelectedPresetId(mode, selectedModePresets, promptStructurePreset);
        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].Id, presetId, StringComparison.Ordinal))
            {
                return presets[i];
            }
        }

        return presets[0];
    }

    /// <summary>Resolves the effective system instruction from custom prompts, selected presets, or mode defaults.</summary>
    // macOS: SettingsStore.resolvedInstruction
    public static string ResolvedInstruction(
        OutputMode mode,
        IReadOnlyDictionary<string, string> selectedModePresets,
        PromptStructurePreset promptStructurePreset,
        IReadOnlyDictionary<string, string> customPrompts)
    {
        ArgumentNullException.ThrowIfNull(selectedModePresets);
        ArgumentNullException.ThrowIfNull(customPrompts);

        string activePresetId = SelectedPresetId(mode, selectedModePresets, promptStructurePreset);
        string modeKey = mode.ToRawValue();

        if (string.Equals(activePresetId, CustomTemplateId, StringComparison.Ordinal)
            && customPrompts.TryGetValue(modeKey, out string? custom)
            && !string.IsNullOrWhiteSpace(custom))
        {
            return LineEndings.NormalizeToLf(custom).Trim();
        }

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].Id, activePresetId, StringComparison.Ordinal))
            {
                return presets[i].SystemInstruction;
            }
        }

        if (customPrompts.TryGetValue(modeKey, out string? fallbackCustom)
            && !string.IsNullOrWhiteSpace(fallbackCustom))
        {
            return LineEndings.NormalizeToLf(fallbackCustom).Trim();
        }

        return mode.GetDefaultSystemInstruction();
    }
}
