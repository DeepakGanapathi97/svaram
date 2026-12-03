using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.AI;

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GeminiGenerateContentRequest))]
[JsonSerializable(typeof(GeminiContent))]
[JsonSerializable(typeof(GeminiContentPart))]
[JsonSerializable(typeof(GeminiInlineAudioData))]
[JsonSerializable(typeof(GeminiSystemInstruction))]
[JsonSerializable(typeof(GeminiTextPart))]
[JsonSerializable(typeof(GeminiGenerationConfig))]
[JsonSerializable(typeof(GeminiThinkingConfig))]
[JsonSerializable(typeof(GeminiResponseSchema))]
[JsonSerializable(typeof(GeminiSchemaProperty))]
[JsonSerializable(typeof(ModelsListPayload))]
[JsonSerializable(typeof(ModelEntryPayload))]
[JsonSerializable(typeof(ExchangeRatePayload))]
internal sealed partial class GeminiJsonContext : JsonSerializerContext
{
}

internal sealed record GeminiGenerateContentRequest(
    [property: JsonPropertyName("contents")] IReadOnlyList<GeminiContent> Contents,
    [property: JsonPropertyName("generationConfig")] GeminiGenerationConfig GenerationConfig,
    [property: JsonPropertyName("systemInstruction")] GeminiSystemInstruction? SystemInstruction = null);

internal sealed record GeminiContent(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("parts")] IReadOnlyList<GeminiContentPart> Parts);

internal sealed record GeminiContentPart(
    [property: JsonPropertyName("inline_data")] GeminiInlineAudioData? InlineData = null,
    [property: JsonPropertyName("text")] string? Text = null);

internal sealed record GeminiInlineAudioData(
    [property: JsonPropertyName("mime_type")] string MimeType,
    [property: JsonPropertyName("data")] string Data);

internal sealed record GeminiSystemInstruction(
    [property: JsonPropertyName("parts")] IReadOnlyList<GeminiTextPart> Parts);

internal sealed record GeminiTextPart(
    [property: JsonPropertyName("text")] string Text);

internal sealed record GeminiGenerationConfig(
    [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens,
    [property: JsonPropertyName("temperature")] double? Temperature = null,
    [property: JsonPropertyName("responseMimeType")] string? ResponseMimeType = null,
    [property: JsonPropertyName("responseSchema")] GeminiResponseSchema? ResponseSchema = null,
    [property: JsonPropertyName("thinkingConfig")] GeminiThinkingConfig? ThinkingConfig = null);

internal sealed record GeminiThinkingConfig(
    [property: JsonPropertyName("thinkingLevel")] string ThinkingLevel);

internal sealed record GeminiResponseSchema(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("properties")] IReadOnlyDictionary<string, GeminiSchemaProperty> Properties,
    [property: JsonPropertyName("required")] IReadOnlyList<string> Required,
    [property: JsonPropertyName("propertyOrdering")] IReadOnlyList<string> PropertyOrdering);

internal sealed record GeminiSchemaProperty(
    [property: JsonPropertyName("type")] string Type);

internal sealed record ModelsListPayload(
    [property: JsonPropertyName("models")] IReadOnlyList<ModelEntryPayload>? Models);

internal sealed record ModelEntryPayload(
    [property: JsonPropertyName("name")] string? Name);

internal sealed record ExchangeRatePayload(
    [property: JsonPropertyName("rates")] Dictionary<string, JsonElement>? Rates);
