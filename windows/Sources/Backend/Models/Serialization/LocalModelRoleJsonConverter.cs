namespace Svaram.Models.Serialization;

internal sealed class LocalModelRoleJsonConverter : RawValueEnumJsonConverter<LocalModelRole>
{
    protected override bool TryParse(string? rawValue, out LocalModelRole value) =>
        LocalModelRoleExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(LocalModelRole value) => value.ToRawValue();
}
