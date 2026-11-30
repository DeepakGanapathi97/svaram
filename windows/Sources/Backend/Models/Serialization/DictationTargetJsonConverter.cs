namespace Svaram.Models.Serialization;

internal sealed class DictationTargetJsonConverter : RawValueEnumJsonConverter<DictationTarget>
{
    protected override bool TryParse(string? rawValue, out DictationTarget value) =>
        DictationTargetExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(DictationTarget value) => value.ToRawValue();
}
