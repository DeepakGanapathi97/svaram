namespace Svaram.Models.Serialization;

internal sealed class UsageCurrencyJsonConverter : RawValueEnumJsonConverter<UsageCurrency>
{
    protected override bool TryParse(string? rawValue, out UsageCurrency value) =>
        UsageCurrencyExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(UsageCurrency value) => value.ToRawValue();
}
