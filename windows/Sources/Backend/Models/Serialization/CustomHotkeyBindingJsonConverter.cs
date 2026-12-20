using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

internal sealed class CustomHotkeyBindingJsonConverter : JsonConverter<CustomHotkeyBinding>
{
    public override CustomHotkeyBinding Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected object for CustomHotkeyBinding.");
        }

        List<int>? keyCodes = null;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name.");
            }

            string? name = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON.");
            }

            if (string.Equals(name, "keyCodes", StringComparison.OrdinalIgnoreCase))
            {
                if (reader.TokenType != JsonTokenType.StartArray)
                {
                    throw new JsonException("Expected keyCodes array.");
                }

                keyCodes = [];
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndArray)
                    {
                        break;
                    }

                    if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int vk))
                    {
                        throw new JsonException("Expected integer virtual key code.");
                    }

                    keyCodes.Add(vk);
                }
            }
            else
            {
                reader.Skip();
            }
        }

        if (keyCodes is null || keyCodes.Count == 0)
        {
            throw new JsonException("CustomHotkeyBinding requires non-empty keyCodes.");
        }

        return new CustomHotkeyBinding(keyCodes);
    }

    public override void Write(Utf8JsonWriter writer, CustomHotkeyBinding value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("keyCodes");
        writer.WriteStartArray();
        foreach (int vk in value.KeyCodes)
        {
            writer.WriteNumberValue(vk);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
