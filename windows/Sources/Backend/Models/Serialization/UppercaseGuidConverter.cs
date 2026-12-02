using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Serializes <see cref="Guid"/> as uppercase hyphenated strings matching Swift UUID encoding.</summary>
internal sealed class UppercaseGuidConverter : JsonConverter<Guid>
{
    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadValue(ref reader);

    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) =>
        WriteValue(writer, value);

    internal static Guid ReadValue(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Expected UUID string.");
        }

        string? text = reader.GetString();
        if (!Guid.TryParse(text, out Guid guid))
        {
            throw new JsonException("Invalid UUID format.");
        }

        return guid;
    }

    internal static void WriteValue(Utf8JsonWriter writer, Guid value)
    {
        Span<char> buffer = stackalloc char[36];
        value.TryFormat(buffer, out _, "D");
        for (int i = 0; i < buffer.Length; i++)
        {
            char c = buffer[i];
            if (c is >= 'a' and <= 'f')
            {
                buffer[i] = (char)(c - ('a' - 'A'));
            }
        }

        writer.WriteStringValue(buffer);
    }
}
