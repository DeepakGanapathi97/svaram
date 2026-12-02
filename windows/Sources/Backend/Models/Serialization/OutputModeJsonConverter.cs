namespace Svaram.Models.Serialization;

internal sealed class OutputModeJsonConverter : RawValueEnumJsonConverter<OutputMode>
{
    protected override bool TryParse(string? rawValue, out OutputMode value) =>
        OutputModeExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(OutputMode value) => value.ToRawValue();
}
