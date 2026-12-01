using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.AI;

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ComposeRequest))]
[JsonSerializable(typeof(ComposeParams))]
[JsonSerializable(typeof(ComposeAppContext))]
[JsonSerializable(typeof(ComposeAudioPayload))]
[JsonSerializable(typeof(ComposeKind))]
[JsonSerializable(typeof(ModelsListPayload))]
[JsonSerializable(typeof(GeminiErrorPayload))]
[JsonSerializable(typeof(ExchangeRatePayload))]
internal sealed partial class ComposeJsonContext : JsonSerializerContext
{
}

internal sealed record ModelsListPayload(
    [property: JsonPropertyName("models")] IReadOnlyList<ModelEntryPayload>? Models);

internal sealed record ModelEntryPayload(
    [property: JsonPropertyName("name")] string? Name);

internal sealed record GeminiErrorPayload(
    [property: JsonPropertyName("error")] GeminiErrorDetailPayload? Error,
    [property: JsonPropertyName("status")] string? Status);

internal sealed record GeminiErrorDetailPayload(
    [property: JsonPropertyName("code")] int? Code,
    [property: JsonPropertyName("message")] string? Message,
    [property: JsonPropertyName("status")] string? Status);

internal sealed record ExchangeRatePayload(
    [property: JsonPropertyName("rates")] Dictionary<string, JsonElement>? Rates);
