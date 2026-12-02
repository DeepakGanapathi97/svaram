using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Matches Swift GeminiUsageMetadata Codable decoding with computed totalTokenCount fallback.</summary>
internal sealed class GeminiUsageMetadataJsonConverter : JsonConverter<GeminiUsageMetadata>
{
    public override GeminiUsageMetadata Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected object for GeminiUsageMetadata.");
        }

        int promptTokenCount = 0;
        int candidatesTokenCount = 0;
        int? totalTokenCount = null;
        int thoughtsTokenCount = 0;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                int resolvedTotal = totalTokenCount ?? (promptTokenCount + candidatesTokenCount);
                return new GeminiUsageMetadata(
                    promptTokenCount: promptTokenCount,
                    candidatesTokenCount: candidatesTokenCount,
                    totalTokenCount: resolvedTotal,
                    thoughtsTokenCount: thoughtsTokenCount);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in GeminiUsageMetadata.");
            }

            string? name = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON in GeminiUsageMetadata.");
            }

            switch (name)
            {
                case "promptTokenCount":
                    promptTokenCount = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "promptTokenCount");
                    break;
                case "candidatesTokenCount":
                    candidatesTokenCount = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "candidatesTokenCount");
                    break;
                case "totalTokenCount":
                    totalTokenCount = JsonReaderHelpers.ReadNullableInt32(ref reader, "totalTokenCount");
                    break;
                case "thoughtsTokenCount":
                    thoughtsTokenCount = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "thoughtsTokenCount");
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        throw new JsonException("Unexpected end of JSON while reading GeminiUsageMetadata.");
    }

    public override void Write(Utf8JsonWriter writer, GeminiUsageMetadata value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("promptTokenCount", value.PromptTokenCount);
        writer.WriteNumber("candidatesTokenCount", value.CandidatesTokenCount);
        writer.WriteNumber("totalTokenCount", value.TotalTokenCount);
        writer.WriteNumber("thoughtsTokenCount", value.ThoughtsTokenCount);
        writer.WriteEndObject();
    }
}
