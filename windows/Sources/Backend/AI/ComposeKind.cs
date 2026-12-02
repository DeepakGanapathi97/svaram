using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.AI;

/// <summary>Identifies the server-side prompt template kind for Svaram Cloud compose requests.</summary>
[JsonConverter(typeof(ComposeKindJsonConverter))]
public enum ComposeKind
{
    /// <summary>Transcribes and optionally formats recorded speech audio.</summary>
    Dictate,

    /// <summary>Smart-contextual re-styling of existing text without audio.</summary>
    SmartTransform,

    /// <summary>Transforms existing text into a specific output mode.</summary>
    Transform,
}

internal static class ComposeKindExtensions
{
    public static string ToWireValue(this ComposeKind kind) => kind switch
    {
        ComposeKind.Dictate => "dictate",
        ComposeKind.SmartTransform => "smart_transform",
        ComposeKind.Transform => "transform",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static bool TryParseWireValue(string? value, out ComposeKind kind)
    {
        switch (value)
        {
            case "dictate":
                kind = ComposeKind.Dictate;
                return true;
            case "smart_transform":
                kind = ComposeKind.SmartTransform;
                return true;
            case "transform":
                kind = ComposeKind.Transform;
                return true;
            default:
                kind = default;
                return false;
        }
    }
}

internal sealed class ComposeKindJsonConverter : JsonConverter<ComposeKind>
{
    public override ComposeKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Expected string token for ComposeKind.");
        }

        string? value = reader.GetString();
        if (ComposeKindExtensions.TryParseWireValue(value, out ComposeKind kind))
        {
            return kind;
        }

        throw new JsonException($"Unknown ComposeKind value '{value}'.");
    }

    public override void Write(Utf8JsonWriter writer, ComposeKind value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToWireValue());
}
