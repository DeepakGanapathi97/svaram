namespace Svaram.Models.Serialization;

internal sealed class PromptStructurePresetJsonConverter : RawValueEnumJsonConverter<PromptStructurePreset>
{
    protected override bool TryParse(string? rawValue, out PromptStructurePreset value) =>
        PromptStructurePresetExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(PromptStructurePreset value) => value.ToRawValue();
}
