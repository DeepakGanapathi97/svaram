namespace Svaram.Models.Serialization;

internal sealed class AppearancePreferenceJsonConverter : RawValueEnumJsonConverter<AppearancePreference>
{
    protected override bool TryParse(string? rawValue, out AppearancePreference value) =>
        AppearancePreferenceExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(AppearancePreference value) => value.ToRawValue();
}
