using System.Text.Json;

namespace Svaram.Models.Serialization;

/// <summary>Provides allocation-light UTF-8 JSON reading helpers for custom model converters.</summary>
internal static class JsonReaderHelpers
{
    internal static string ReadRequiredString(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected string for property '{propertyName}'.");
        }

        return reader.GetString() ?? throw new JsonException($"Expected non-null string for property '{propertyName}'.");
    }

    internal static string ReadOptionalStringOrEmpty(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return string.Empty;
        }

        return ReadRequiredString(ref reader, propertyName);
    }

    internal static string? ReadNullableString(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return ReadRequiredString(ref reader, propertyName);
    }

    internal static int ReadRequiredInt32(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int value))
        {
            throw new JsonException($"Expected Int32 for property '{propertyName}'.");
        }

        return value;
    }

    internal static int? ReadNullableInt32(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return ReadRequiredInt32(ref reader, propertyName);
    }

    internal static double ReadRequiredDouble(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out double value) || !double.IsFinite(value))
        {
            throw new JsonException($"Expected finite Double for property '{propertyName}'.");
        }

        return value;
    }

    internal static double? ReadNullableDouble(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return ReadRequiredDouble(ref reader, propertyName);
    }

    internal static bool ReadRequiredBoolean(ref Utf8JsonReader reader, string propertyName)
    {
        return reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            _ => throw new JsonException($"Expected boolean for property '{propertyName}'."),
        };
    }

    internal static Dictionary<string, string> ReadStringDictionary(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected object for property '{propertyName}'.");
        }

        Dictionary<string, string> result = new(StringComparer.Ordinal);
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"Expected property name in '{propertyName}'.");
            }

            string key = reader.GetString() ?? string.Empty;
            if (!reader.Read() || reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException($"Expected string value for '{propertyName}.{key}'.");
            }

            result[key] = reader.GetString() ?? string.Empty;
        }

        throw new JsonException($"Unexpected end of JSON while reading '{propertyName}'.");
    }

    internal static Dictionary<string, int>? ReadNullableIntDictionary(ref Utf8JsonReader reader, string propertyName)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected object or null for property '{propertyName}'.");
        }

        Dictionary<string, int> result = new(StringComparer.Ordinal);
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"Expected property name in '{propertyName}'.");
            }

            string key = reader.GetString() ?? string.Empty;
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int val))
            {
                throw new JsonException($"Expected integer value for '{propertyName}.{key}'.");
            }

            result[key] = val;
        }

        throw new JsonException($"Unexpected end of JSON while reading '{propertyName}'.");
    }
}
