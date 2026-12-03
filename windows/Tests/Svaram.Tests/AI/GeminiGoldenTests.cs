using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Svaram.AI;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies every macOS direct Gemini request golden in gemini-requests.json.gz matches C# byte-for-byte.</summary>
public sealed class GeminiGoldenTests
{
    private static readonly JsonWriterOptions CanonicalWriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Asserts prewarm, verifyApiKey, and every dictate/smart_transform/transform request matches macOS byte-for-byte.</summary>
    [Fact]
    [Trait("Parity", "WindowsGoldenExportTests.exportGoldens")]
    public void DirectGeminiRequestGoldensMatchMacOSByteForByte()
    {
        using JsonDocument geminiDoc = FixtureLoader.LoadDocument("gemini-requests.json.gz");
        using JsonDocument promptDoc = FixtureLoader.LoadDocument("prompts.json.gz");

        JsonElement geminiRoot = geminiDoc.RootElement;
        byte[] opusStubBytes = Convert.FromBase64String(geminiRoot.GetProperty("opusStub").GetProperty("base64").GetString()!);
        byte[] wavStubBytes = Convert.FromBase64String(geminiRoot.GetProperty("wavStub").GetProperty("base64").GetString()!);
        string opusStubBase64 = Convert.ToBase64String(opusStubBytes);
        string wavStubBase64 = Convert.ToBase64String(wavStubBytes);

        AssertWireRequestSpec(
            geminiRoot.GetProperty("prewarmRequest"),
            expectedMethod: "HEAD",
            expectedUrl: GeminiRequestBuilder.BuildPrewarmUri(null).ToString(),
            expectPostHeaders: false);

        AssertWireRequestSpec(
            geminiRoot.GetProperty("verifyApiKeyRequest"),
            expectedMethod: "GET",
            expectedUrl: GeminiRequestBuilder.BuildVerifyApiKeyUri(null).ToString(),
            expectPostHeaders: false);

        Dictionary<string, JsonElement> promptLookup = new(StringComparer.Ordinal);
        foreach (JsonElement promptCase in promptDoc.RootElement.EnumerateArray())
        {
            promptLookup[promptCase.GetProperty("id").GetString()!] = promptCase;
        }

        JsonElement[] cases = geminiRoot.GetProperty("cases").EnumerateArray().ToArray();
        Assert.True(cases.Length > 2976, $"Expected > 2976 Gemini request goldens, got {cases.Length}.");

        const string testApiKey = "  AIzaTestGoldenKey  ";
        Uri expectedStreamUri = GeminiRequestBuilder.BuildStreamGenerateContentUri(null, GeminiModelInfo.DefaultModelId);
        int opusCount = 0;
        int wavCount = 0;
        int smartTransformCount = 0;
        int transformCount = 0;

        foreach (JsonElement item in cases)
        {
            string caseId = item.GetProperty("id").GetString()!;
            string kind = item.GetProperty("kind").GetString()!;
            string lookupId = kind == "dictate_wav" && caseId.EndsWith("/wav", StringComparison.Ordinal)
                ? caseId[..^4]
                : caseId;

            Assert.True(promptLookup.TryGetValue(lookupId, out JsonElement promptCase), $"Missing prompt golden '{lookupId}' for Gemini golden '{caseId}'.");
            JsonElement paramEl = promptCase.GetProperty("params");
            ActiveAppContext? appContext = JsonSerializer.Deserialize(
                paramEl.GetProperty("appContext").GetRawText(),
                SvaramJsonContext.Default.ActiveAppContext);
            Assert.NotNull(appContext);

            string[] dictionaryTerms = paramEl.GetProperty("dictionaryTerms")
                .EnumerateArray()
                .Select(e => e.GetString()!)
                .ToArray();
            bool includeCursorContext = paramEl.GetProperty("includeCursorContext").GetBoolean();
            bool enableDynamicPersona = paramEl.GetProperty("enableDynamicPersona").GetBoolean();

            GeminiGenerateContentRequest builtRequest;
            string? expectedAudioMime = null;
            string? expectedAudioBase64 = null;

            switch (kind)
            {
                case "dictate":
                case "dictate_wav":
                {
                    expectedAudioMime = item.GetProperty("audioMimeType").GetString()!;
                    byte[] audioBytes = string.Equals(expectedAudioMime, "audio/wav", StringComparison.Ordinal)
                        ? wavStubBytes
                        : opusStubBytes;
                    expectedAudioBase64 = string.Equals(expectedAudioMime, "audio/wav", StringComparison.Ordinal)
                        ? wavStubBase64
                        : opusStubBase64;
                    if (string.Equals(expectedAudioMime, "audio/wav", StringComparison.Ordinal))
                    {
                        wavCount++;
                    }
                    else
                    {
                        opusCount++;
                    }

                    string modeRaw = paramEl.GetProperty("mode").GetString()!;
                    Assert.True(OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode));
                    bool skipPolishing = paramEl.GetProperty("skipPolishing").GetBoolean();
                    string customInstruction = paramEl.GetProperty("customInstruction").GetString()!;
                    double? audioDurationSeconds = paramEl.TryGetProperty("audioDurationSeconds", out JsonElement durEl) && durEl.ValueKind != JsonValueKind.Null
                        ? durEl.GetDouble()
                        : null;

                    double? resolvedDuration = GeminiRequestBuilder.ResolveAudioDurationSeconds(
                        audioBytes,
                        expectedAudioMime,
                        audioDurationSeconds);

                    builtRequest = GeminiRequestBuilder.BuildDictationRequest(
                        audioData: audioBytes,
                        mimeType: expectedAudioMime,
                        audioDurationSeconds: resolvedDuration,
                        mode: mode,
                        skipPolishing: skipPolishing,
                        customSystemInstruction: customInstruction,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona);
                    break;
                }
                case "smart_transform":
                {
                    smartTransformCount++;
                    string sourceText = paramEl.GetProperty("sourceText").GetString()!;
                    builtRequest = GeminiRequestBuilder.BuildSmartTransformRequest(
                        sourceText: sourceText,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona);
                    break;
                }
                case "transform":
                {
                    transformCount++;
                    string modeRaw = paramEl.GetProperty("mode").GetString()!;
                    Assert.True(OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode));
                    string sourceText = paramEl.GetProperty("sourceText").GetString()!;
                    string customInstruction = paramEl.GetProperty("customInstruction").GetString()!;
                    builtRequest = GeminiRequestBuilder.BuildTransformRequest(
                        sourceText: sourceText,
                        targetMode: mode,
                        customSystemInstruction: customInstruction,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona);
                    break;
                }
                default:
                    throw new InvalidOperationException($"Unexpected Gemini request golden kind '{kind}'.");
            }

            byte[] utf8Body = GeminiRequestBuilder.SerializeToUtf8Bytes(builtRequest);
            using HttpRequestMessage httpRequest = GeminiRequestBuilder.BuildGenerateContentHttpRequest(
                expectedStreamUri,
                testApiKey.Trim(),
                utf8Body);

            Assert.Equal(item.GetProperty("method").GetString(), httpRequest.Method.Method);
            Assert.Equal(item.GetProperty("url").GetString(), httpRequest.RequestUri?.ToString());

            Dictionary<string, string> actualHeaders = new(StringComparer.OrdinalIgnoreCase)
            {
                ["x-goog-api-key"] = Assert.Single(httpRequest.Headers.GetValues("x-goog-api-key")) == testApiKey.Trim() ? "<key>" : "WRONG",
                ["Accept"] = Assert.Single(httpRequest.Headers.Accept).MediaType!,
                ["Content-Type"] = httpRequest.Content!.Headers.ContentType!.MediaType!,
            };
            Assert.False(httpRequest.Headers.Contains("User-Agent"));
            Assert.False(httpRequest.Headers.Contains(string.Concat("X-Svaram-", "Client-Key")));
            AssertHeadersEqual(caseId, item.GetProperty("headers"), actualHeaders);

            string actualCanonical = CanonicalizeAndVerifyAudioPart(caseId, utf8Body, expectedAudioMime, expectedAudioBase64);
            string expectedCanonical = CanonicalizeJsonElement(item.GetProperty("body"));
            if (!string.Equals(expectedCanonical, actualCanonical, StringComparison.Ordinal))
            {
                Assert.Fail($"Gemini body mismatch for case '{caseId}'.\nExpected: {expectedCanonical}\nActual:   {actualCanonical}");
            }
        }

        Assert.Equal(1788, opusCount);
        Assert.Equal(80, wavCount);
        Assert.Equal(324, smartTransformCount);
        Assert.Equal(864, transformCount);
    }

    private static void AssertWireRequestSpec(
        JsonElement spec,
        string expectedMethod,
        string expectedUrl,
        bool expectPostHeaders)
    {
        Assert.Equal(expectedMethod, spec.GetProperty("method").GetString());
        Assert.Equal(expectedUrl, spec.GetProperty("url").GetString());
        JsonElement headers = spec.GetProperty("headers");
        Assert.Equal("<key>", headers.GetProperty("x-goog-api-key").GetString());
        Assert.False(headers.TryGetProperty("User-Agent", out _));
        Assert.False(headers.TryGetProperty(string.Concat("X-Svaram-", "Client-Key"), out _));
        if (!expectPostHeaders)
        {
            Assert.False(headers.TryGetProperty("Content-Type", out _));
        }
    }

    private static void AssertHeadersEqual(
        string caseId,
        JsonElement expectedHeaders,
        Dictionary<string, string> actualHeaders)
    {
        Dictionary<string, string> expected = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty prop in expectedHeaders.EnumerateObject())
        {
            expected[prop.Name] = prop.Value.GetString()!;
        }

        Assert.True(
            expected.Count == actualHeaders.Count && expected.All(kv => actualHeaders.TryGetValue(kv.Key, out string? v) && string.Equals(kv.Value, v, StringComparison.Ordinal)),
            $"Headers mismatch for '{caseId}': expected [{string.Join(", ", expected.Select(kv => $"{kv.Key}={kv.Value}"))}], actual [{string.Join(", ", actualHeaders.Select(kv => $"{kv.Key}={kv.Value}"))}].");
    }

    private static string CanonicalizeAndVerifyAudioPart(
        string caseId,
        byte[] utf8Body,
        string? expectedAudioMime,
        string? expectedAudioBase64)
    {
        JsonNode? rootNode = JsonNode.Parse(utf8Body);
        Assert.NotNull(rootNode);

        if (expectedAudioMime is not null)
        {
            JsonObject inlineData = rootNode["contents"]?[0]?["parts"]?[0]?["inline_data"]?.AsObject()
                ?? throw new InvalidOperationException($"Missing inline_data for case '{caseId}'.");
            Assert.Equal(expectedAudioMime, inlineData["mime_type"]?.GetValue<string>());
            Assert.Equal(expectedAudioBase64, inlineData["data"]?.GetValue<string>());
            inlineData["data"] = "<audio-base64>";
        }

        return CanonicalizeJsonNode(rootNode);
    }

    private static string CanonicalizeJsonElement(JsonElement element)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, CanonicalWriterOptions))
        {
            WriteCanonicalElement(writer, element);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string CanonicalizeJsonNode(JsonNode? node)
    {
        using JsonDocument doc = JsonDocument.Parse(node is null ? "null" : node.ToJsonString());
        return CanonicalizeJsonElement(doc.RootElement);
    }

    private static void WriteCanonicalElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty prop in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(prop.Name);
                    WriteCanonicalElement(writer, prop.Value);
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement child in element.EnumerateArray())
                {
                    WriteCanonicalElement(writer, child);
                }

                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;

            case JsonValueKind.Number:
                if (element.TryGetInt64(out long longVal))
                {
                    writer.WriteNumberValue(longVal);
                }
                else
                {
                    double dblVal = element.GetDouble();
                    string formatted = dblVal.ToString("R", CultureInfo.InvariantCulture);
                    writer.WriteRawValue(formatted);
                }

                break;

            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;

            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;

            case JsonValueKind.Null:
                writer.WriteNullValue();
                break;

            default:
                throw new InvalidOperationException($"Unsupported JsonValueKind {element.ValueKind}.");
        }
    }
}
