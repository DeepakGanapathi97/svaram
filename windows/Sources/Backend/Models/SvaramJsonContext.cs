using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Source-generated JSON serialization context for persisted Svaram models.</summary>
[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters =
    [
        typeof(AppleReferenceDateConverter),
        typeof(UppercaseGuidConverter),
        typeof(OutputModeJsonConverter),
        typeof(PromptStructurePresetJsonConverter),
        typeof(HotkeyOptionJsonConverter),
        typeof(CustomHotkeyBindingJsonConverter),
        typeof(AppearancePreferenceJsonConverter),
        typeof(SetupStepIDJsonConverter),
        typeof(HubTabJsonConverter),
        typeof(HistoryRetentionOptionJsonConverter),
        typeof(DictationTargetJsonConverter),
        typeof(UsageCurrencyJsonConverter),
        typeof(ActiveAppContextJsonConverter),
        typeof(DictationRecordJsonConverter),
        typeof(UsageEventJsonConverter),
        typeof(GeminiUsageMetadataJsonConverter),
        typeof(LocalModelRoleJsonConverter),
    ])]
[JsonSerializable(typeof(DictationRecord))]
[JsonSerializable(typeof(List<DictationRecord>))]
[JsonSerializable(typeof(UsageEvent))]
[JsonSerializable(typeof(List<UsageEvent>))]
[JsonSerializable(typeof(LocalModelEntry))]
[JsonSerializable(typeof(List<LocalModelEntry>))]
[JsonSerializable(typeof(ActiveAppContext))]
[JsonSerializable(typeof(GeminiUsageMetadata))]
[JsonSerializable(typeof(OutputMode))]
[JsonSerializable(typeof(PromptStructurePreset))]
[JsonSerializable(typeof(HotkeyOption))]
[JsonSerializable(typeof(CustomHotkeyBinding))]
[JsonSerializable(typeof(AppearancePreference))]
[JsonSerializable(typeof(SetupStepID))]
[JsonSerializable(typeof(HubTab))]
[JsonSerializable(typeof(HistoryRetentionOption))]
[JsonSerializable(typeof(DictationTarget))]
[JsonSerializable(typeof(UsageCurrency))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(string))]
public sealed partial class SvaramJsonContext : JsonSerializerContext
{
}
