using System.Text.Json;
using System.Text.Json.Serialization;

namespace Svaram.Models.Serialization;

/// <summary>Matches Swift ActiveAppContext Codable defaults when keys are omitted or null.</summary>
internal sealed class ActiveAppContextJsonConverter : JsonConverter<ActiveAppContext>
{
    public override ActiveAppContext Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected object for ActiveAppContext.");
        }

        string appName = "Mac";
        string bundleId = string.Empty;
        string category = "General";
        string windowTitle = string.Empty;
        string documentName = string.Empty;
        string selectedText = string.Empty;
        string surroundingText = string.Empty;
        bool isSecureField = false;
        int processIdentifier = 0;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new ActiveAppContext(
                    appName: appName,
                    bundleId: bundleId,
                    category: category,
                    windowTitle: windowTitle,
                    documentName: documentName,
                    selectedText: selectedText,
                    surroundingText: surroundingText,
                    isSecureField: isSecureField,
                    processIdentifier: processIdentifier);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in ActiveAppContext.");
            }

            string? name = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON in ActiveAppContext.");
            }

            switch (name)
            {
                case "appName":
                    appName = reader.TokenType == JsonTokenType.Null
                        ? "Mac"
                        : JsonReaderHelpers.ReadRequiredString(ref reader, "appName");
                    break;
                case "bundleId":
                    bundleId = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "bundleId");
                    break;
                case "category":
                    category = reader.TokenType == JsonTokenType.Null
                        ? "General"
                        : JsonReaderHelpers.ReadRequiredString(ref reader, "category");
                    break;
                case "windowTitle":
                    windowTitle = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "windowTitle");
                    break;
                case "documentName":
                    documentName = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "documentName");
                    break;
                case "selectedText":
                    selectedText = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "selectedText");
                    break;
                case "surroundingText":
                    surroundingText = JsonReaderHelpers.ReadOptionalStringOrEmpty(ref reader, "surroundingText");
                    break;
                case "isSecureField":
                    isSecureField = reader.TokenType != JsonTokenType.Null && JsonReaderHelpers.ReadRequiredBoolean(ref reader, "isSecureField");
                    break;
                case "processIdentifier":
                    processIdentifier = reader.TokenType == JsonTokenType.Null ? 0 : JsonReaderHelpers.ReadRequiredInt32(ref reader, "processIdentifier");
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        throw new JsonException("Unexpected end of JSON while reading ActiveAppContext.");
    }

    public override void Write(Utf8JsonWriter writer, ActiveAppContext value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("appName", value.AppName);
        writer.WriteString("bundleId", value.BundleId);
        writer.WriteString("category", value.Category);
        writer.WriteString("windowTitle", value.WindowTitle);
        writer.WriteString("documentName", value.DocumentName);
        writer.WriteString("selectedText", value.SelectedText);
        writer.WriteString("surroundingText", value.SurroundingText);
        writer.WriteBoolean("isSecureField", value.IsSecureField);
        writer.WriteNumber("processIdentifier", value.ProcessIdentifier);
        writer.WriteEndObject();
    }
}
