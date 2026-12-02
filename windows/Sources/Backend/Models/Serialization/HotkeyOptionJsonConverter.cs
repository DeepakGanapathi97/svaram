namespace Svaram.Models.Serialization;

internal sealed class HotkeyOptionJsonConverter : RawValueEnumJsonConverter<HotkeyOption>
{
    protected override bool TryParse(string? rawValue, out HotkeyOption value) =>
        HotkeyOptionExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(HotkeyOption value) => value.ToRawValue();
}
