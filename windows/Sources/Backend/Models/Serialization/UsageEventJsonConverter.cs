using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Matches Swift UsageEvent Codable defaults and wordCount fallback.</summary>
internal sealed class UsageEventJsonConverter : JsonConverter<UsageEvent>
{
    public override UsageEvent Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected object for UsageEvent.");
        }

        Guid? id = null;
        DateTimeOffset? timestamp = null;
        double audioDurationSeconds = 0;
        int inputTokens = 0;
        int outputTokens = 0;
        int decodedWords = 0;
        bool isPolished = false;
        string modelStt = GeminiModelInfo.DefaultModelId;
        string? modelRewriter = null;
        double estimatedCostUsd = 0;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                int resolvedWords = decodedWords > 0
                    ? decodedWords
                    : audioDurationSeconds > 0
                        ? Math.Max(1, (int)Math.Round(audioDurationSeconds * 2.5, MidpointRounding.AwayFromZero))
                        : 0;

                return new UsageEvent(
                    id: id ?? Guid.NewGuid(),
                    timestamp: timestamp ?? DateTimeOffset.UtcNow,
                    audioDurationSeconds: audioDurationSeconds,
                    inputTokens: inputTokens,
                    outputTokens: outputTokens,
                    wordCount: resolvedWords,
                    isPolished: isPolished,
                    modelStt: modelStt,
                    modelRewriter: modelRewriter,
                    estimatedCostUsd: estimatedCostUsd);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in UsageEvent.");
            }

            string? name = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON in UsageEvent.");
            }

            switch (name)
            {
                case "id":
                    id = reader.TokenType == JsonTokenType.Null ? null : UppercaseGuidConverter.ReadValue(ref reader);
                    break;
                case "timestamp":
                    timestamp = reader.TokenType == JsonTokenType.Null ? null : AppleReferenceDateConverter.ReadValue(ref reader);
                    break;
                case "audioDurationSeconds":
                    audioDurationSeconds = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredDouble(ref reader, "audioDurationSeconds");
                    break;
                case "inputTokens":
                    inputTokens = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "inputTokens");
                    break;
                case "outputTokens":
                    outputTokens = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "outputTokens");
                    break;
                case "wordCount":
                    decodedWords = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "wordCount");
                    break;
                case "isPolished":
                    isPolished = reader.TokenType != JsonTokenType.Null && JsonReaderHelpers.ReadRequiredBoolean(ref reader, "isPolished");
                    break;
                case "modelSTT":
                    modelStt = reader.TokenType == JsonTokenType.Null
                        ? GeminiModelInfo.DefaultModelId
                        : JsonReaderHelpers.ReadRequiredString(ref reader, "modelSTT");
                    break;
                case "modelRewriter":
                    modelRewriter = JsonReaderHelpers.ReadNullableString(ref reader, "modelRewriter");
                    break;
                case "estimatedCostUSD":
                    estimatedCostUsd = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredDouble(ref reader, "estimatedCostUSD");
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        throw new JsonException("Unexpected end of JSON while reading UsageEvent.");
    }

    public override void Write(Utf8JsonWriter writer, UsageEvent value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        UppercaseGuidConverter.WriteValue(writer, value.Id);
        writer.WritePropertyName("timestamp");
        AppleReferenceDateConverter.WriteValue(writer, value.Timestamp);
        writer.WriteNumber("audioDurationSeconds", value.AudioDurationSeconds);
        writer.WriteNumber("inputTokens", value.InputTokens);
        writer.WriteNumber("outputTokens", value.OutputTokens);
        writer.WriteNumber("wordCount", value.WordCount);
        writer.WriteBoolean("isPolished", value.IsPolished);
        writer.WriteString("modelSTT", value.ModelStt);
        if (value.ModelRewriter is not null)
        {
            writer.WriteString("modelRewriter", value.ModelRewriter);
        }

        writer.WriteNumber("estimatedCostUSD", value.EstimatedCostUsd);
        writer.WriteEndObject();
    }
}
