namespace Svaram.Models.Serialization;

internal sealed class SetupStepIDJsonConverter : RawValueEnumJsonConverter<SetupStepID>
{
    protected override bool TryParse(string? rawValue, out SetupStepID value) =>
        SetupStepIDExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(SetupStepID value) => value.ToRawValue();
}
