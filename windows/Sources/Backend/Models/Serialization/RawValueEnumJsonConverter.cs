using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Base converter for enums serialized as Swift raw strings.</summary>
internal abstract class RawValueEnumJsonConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    public sealed override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected string token for {typeof(TEnum).Name}.");
        }

        string? raw = reader.GetString();
        if (!TryParse(raw, out TEnum value))
        {
            throw new JsonException($"Unknown {typeof(TEnum).Name} raw value '{raw}'.");
        }

        return value;
    }

    public sealed override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
        writer.WriteStringValue(ToRaw(value));

    protected abstract bool TryParse(string? rawValue, out TEnum value);

    protected abstract string ToRaw(TEnum value);
}
