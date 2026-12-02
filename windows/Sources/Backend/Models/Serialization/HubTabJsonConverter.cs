namespace Svaram.Models.Serialization;

internal sealed class HubTabJsonConverter : RawValueEnumJsonConverter<HubTab>
{
    protected override bool TryParse(string? rawValue, out HubTab value) =>
        HubTabExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(HubTab value) => value.ToRawValue();
}
