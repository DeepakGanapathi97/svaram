using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Matches Swift DictationRecord Codable contract, including legacy missing optional fields.</summary>
internal sealed class DictationRecordJsonConverter : JsonConverter<DictationRecord>
{
    public override DictationRecord Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected object for DictationRecord.");
        }

        Guid? id = null;
        DateTimeOffset? timestamp = null;
        double? durationSeconds = null;
        OutputMode? activeMode = null;
        string? modelId = null;
        string? targetAppName = null;
        string? actionTag = null;
        string targetBundleId = string.Empty;
        string targetAppCategory = string.Empty;
        string windowTitle = string.Empty;
        string documentName = string.Empty;
        string? originalTranscript = null;
        Dictionary<string, string>? variants = null;
        bool? isShowingOriginal = null;
        int? latencyMs = null;
        int? promptTokens = null;
        int? candidateTokens = null;
        double? estimatedCostUsd = null;
        Dictionary<string, int>? stageTimings = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (id is null
                    || timestamp is null
                    || durationSeconds is null
                    || activeMode is null
                    || modelId is null
                    || targetAppName is null
                    || originalTranscript is null
                    || variants is null
                    || isShowingOriginal is null
                    || latencyMs is null)
                {
                    throw new JsonException("DictationRecord JSON is missing one or more required properties.");
                }

                return new DictationRecord(
                    id: id.Value,
                    timestamp: timestamp.Value,
                    durationSeconds: durationSeconds.Value,
                    activeMode: activeMode.Value,
                    modelId: modelId,
                    targetAppName: targetAppName,
                    actionTag: actionTag,
                    targetBundleId: targetBundleId,
                    targetAppCategory: targetAppCategory,
                    windowTitle: windowTitle,
                    documentName: documentName,
                    originalTranscript: originalTranscript,
                    variants: variants,
                    isShowingOriginal: isShowingOriginal.Value,
                    latencyMs: latencyMs.Value,
                    promptTokens: promptTokens,
                    candidateTokens: candidateTokens,
                    estimatedCostUsd: estimatedCostUsd,
                    stageTimings: stageTimings);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in DictationRecord.");
            }

            string? name = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON in DictationRecord.");
            }

            switch (name)
            {
                case "id":
                    id = UppercaseGuidConverter.ReadValue(ref reader);
                    break;
                case "timestamp":
                    timestamp = AppleReferenceDateConverter.ReadValue(ref reader);
                    break;
                case "durationSeconds":
                    durationSeconds = JsonReaderHelpers.ReadRequiredDouble(ref reader, "durationSeconds");
                    break;
                case "activeMode":
                    string modeRaw = JsonReaderHelpers.ReadRequiredString(ref reader, "activeMode");
                    if (!OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode parsedMode))
                    {
                        throw new JsonException($"Unknown OutputMode raw value '{modeRaw}'.");
                    }

                    activeMode = parsedMode;
                    break;
                case "modelId":
                    modelId = JsonReaderHelpers.ReadRequiredString(ref reader, "modelId");
                    break;
                case "targetAppName":
                    targetAppName = JsonReaderHelpers.ReadRequiredString(ref reader, "targetAppName");
                    break;
                case "actionTag":
                    actionTag = JsonReaderHelpers.ReadNullableString(ref reader, "actionTag");
                    break;
                case "targetBundleId":
                    targetBundleId = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "targetBundleId");
                    break;
                case "targetAppCategory":
                    targetAppCategory = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "targetAppCategory");
                    break;
                case "windowTitle":
                    windowTitle = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "windowTitle");
                    break;
                case "documentName":
                    documentName = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "documentName");
                    break;
                case "originalTranscript":
                    originalTranscript = JsonReaderHelpers.ReadRequiredString(ref reader, "originalTranscript");
                    break;
                case "variants":
                    variants = JsonReaderHelpers.ReadStringDictionary(ref reader, "variants");
                    break;
                case "isShowingOriginal":
                    isShowingOriginal = JsonReaderHelpers.ReadRequiredBoolean(ref reader, "isShowingOriginal");
                    break;
                case "latencyMs":
                    latencyMs = JsonReaderHelpers.ReadRequiredInt32(ref reader, "latencyMs");
                    break;
                case "promptTokens":
                    promptTokens = JsonReaderHelpers.ReadNullableInt32(ref reader, "promptTokens");
                    break;
                case "candidateTokens":
                    candidateTokens = JsonReaderHelpers.ReadNullableInt32(ref reader, "candidateTokens");
                    break;
                case "estimatedCostUSD":
                    estimatedCostUsd = JsonReaderHelpers.ReadNullableDouble(ref reader, "estimatedCostUSD");
                    break;
                case "stageTimings":
                    stageTimings = JsonReaderHelpers.ReadNullableIntDictionary(ref reader, "stageTimings");
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        throw new JsonException("Unexpected end of JSON while reading DictationRecord.");
    }

    public override void Write(Utf8JsonWriter writer, DictationRecord value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("id");
        UppercaseGuidConverter.WriteValue(writer, value.Id);
        writer.WritePropertyName("timestamp");
        AppleReferenceDateConverter.WriteValue(writer, value.Timestamp);
        writer.WriteNumber("durationSeconds", value.DurationSeconds);
        writer.WriteString("activeMode", value.ActiveMode.ToRawValue());
        writer.WriteString("modelId", value.ModelId);
        writer.WriteString("targetAppName", value.TargetAppName);
        if (value.ActionTag is not null)
        {
            writer.WriteString("actionTag", value.ActionTag);
        }

        writer.WriteString("targetBundleId", value.TargetBundleId);
        writer.WriteString("targetAppCategory", value.TargetAppCategory);
        writer.WriteString("windowTitle", value.WindowTitle);
        writer.WriteString("documentName", value.DocumentName);
        writer.WriteString("originalTranscript", value.OriginalTranscript);

        writer.WriteStartObject("variants");
        foreach ((string modeKey, string text) in value.Variants)
        {
            writer.WriteString(modeKey, text);
        }

        writer.WriteEndObject();

        writer.WriteBoolean("isShowingOriginal", value.IsShowingOriginal);
        writer.WriteNumber("latencyMs", value.LatencyMs);
        if (value.PromptTokens is { } promptTokens)
        {
            writer.WriteNumber("promptTokens", promptTokens);
        }

        if (value.CandidateTokens is { } candidateTokens)
        {
            writer.WriteNumber("candidateTokens", candidateTokens);
        }

        if (value.EstimatedCostUsd is { } costUsd)
        {
            writer.WriteNumber("estimatedCostUSD", costUsd);
        }

        if (value.StageTimings is not null)
        {
            writer.WriteStartObject("stageTimings");
            foreach ((string stage, int ms) in value.StageTimings)
            {
                writer.WriteNumber(stage, ms);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }
}
