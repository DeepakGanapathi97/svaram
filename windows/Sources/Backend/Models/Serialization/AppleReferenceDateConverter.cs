using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Serializes <see cref="DateTimeOffset"/> as numeric seconds since Apple reference date 2001-01-01T00:00:00Z.</summary>
internal sealed class AppleReferenceDateConverter : JsonConverter<DateTimeOffset>
{
    private static readonly DateTimeOffset AppleReferenceEpoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadValue(ref reader);

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        WriteValue(writer, value);

    internal static DateTimeOffset ReadValue(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out double seconds) || !double.IsFinite(seconds))
        {
            throw new JsonException("Expected a finite numeric Apple reference timestamp.");
        }

        try
        {
            return AppleReferenceEpoch.AddSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new JsonException("Apple reference timestamp is out of DateTimeOffset range.", ex);
        }
    }

    internal static void WriteValue(Utf8JsonWriter writer, DateTimeOffset value)
    {
        double seconds = (value.ToUniversalTime() - AppleReferenceEpoch).TotalSeconds;
        writer.WriteNumberValue(seconds);
    }
}
