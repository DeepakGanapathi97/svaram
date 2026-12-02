namespace Svaram.Models.Serialization;

internal sealed class HistoryRetentionOptionJsonConverter : RawValueEnumJsonConverter<HistoryRetentionOption>
{
    protected override bool TryParse(string? rawValue, out HistoryRetentionOption value) =>
        HistoryRetentionOptionExtensions.TryParseRawValue(rawValue, out value);

    protected override string ToRaw(HistoryRetentionOption value) => value.ToRawValue();
}
