using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies byte-exact JSON schema compatibility with Swift Codable fixtures and round-trip invariants.</summary>
public sealed class JsonSchemaTests
{
    private static readonly DateTimeOffset AppleReferenceEpoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Decodes sampleDictationRecord and sampleUsageEvent from models.json, re-encodes them, and asserts semantic equality.</summary>
    [Fact]
    public void SampleDictationRecordAndUsageEventRoundTripSemanticallyEqualToFixture()
    {
        using JsonDocument fixtureDoc = FixtureLoader.LoadDocument("models.json.gz");
        JsonElement root = fixtureDoc.RootElement;

        JsonElement expectedRecordElement = root.GetProperty("sampleDictationRecord");
        string expectedRecordJson = expectedRecordElement.GetRawText();
        DictationRecord? record = JsonSerializer.Deserialize(expectedRecordJson, SvaramJsonContext.Default.DictationRecord);
        Assert.NotNull(record);

        string reencodedRecordJson = JsonSerializer.Serialize(record, SvaramJsonContext.Default.DictationRecord);
        using JsonDocument actualRecordDoc = JsonDocument.Parse(reencodedRecordJson);
        AssertJsonElementsSemanticallyEqual(expectedRecordElement, actualRecordDoc.RootElement, "sampleDictationRecord");

        // Verify uppercase UUID and numeric Apple reference timestamp in re-encoded JSON
        Assert.Equal("11111111-2222-3333-4444-555555555555", actualRecordDoc.RootElement.GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Number, actualRecordDoc.RootElement.GetProperty("timestamp").ValueKind);
        Assert.Equal(750_000_000, actualRecordDoc.RootElement.GetProperty("timestamp").GetInt64());

        JsonElement expectedUsageElement = root.GetProperty("sampleUsageEvent");
        string expectedUsageJson = expectedUsageElement.GetRawText();
        UsageEvent? usageEvent = JsonSerializer.Deserialize(expectedUsageJson, SvaramJsonContext.Default.UsageEvent);
        Assert.NotNull(usageEvent);

        string reencodedUsageJson = JsonSerializer.Serialize(usageEvent, SvaramJsonContext.Default.UsageEvent);
        using JsonDocument actualUsageDoc = JsonDocument.Parse(reencodedUsageJson);
        AssertJsonElementsSemanticallyEqual(expectedUsageElement, actualUsageDoc.RootElement, "sampleUsageEvent");
        Assert.Equal("66666666-7777-8888-9999-AAAAAAAAAAAA", actualUsageDoc.RootElement.GetProperty("id").GetString());
        Assert.Equal(750_000_000, actualUsageDoc.RootElement.GetProperty("timestamp").GetInt64());
    }

    /// <summary>Verifies legacy DictationRecord JSON without optional keys decodes cleanly and omits null properties on encode.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.usageMetricsWpmAndRecordFormatting")]
    public void LegacyDictationRecordAndUsageEventDecodingMatchesSwift()
    {
        const string legacyRecordJson = """{"id":"00000000-0000-0000-0000-000000000001","timestamp":0,"durationSeconds":4.0,"activeMode":"polish","modelId":"gemini-3.5-flash-lite","targetAppName":"Notes","originalTranscript":"test words","variants":{"polish":"Test words."},"isShowingOriginal":false,"latencyMs":120}""";
        DictationRecord? record = JsonSerializer.Deserialize(legacyRecordJson, SvaramJsonContext.Default.DictationRecord);
        Assert.NotNull(record);
        Assert.Equal(Guid.Parse("00000000-0000-0000-0000-000000000001"), record.Id);
        Assert.Equal(AppleReferenceEpoch, record.Timestamp);
        Assert.Equal(string.Empty, record.TargetBundleId);
        Assert.Equal(string.Empty, record.TargetAppCategory);
        Assert.Equal(string.Empty, record.WindowTitle);
        Assert.Equal(string.Empty, record.DocumentName);
        Assert.Null(record.ActionTag);
        Assert.Null(record.PromptTokens);
        Assert.Null(record.CandidateTokens);
        Assert.Null(record.EstimatedCostUsd);
        Assert.Null(record.StageTimings);

        string serialized = JsonSerializer.Serialize(record, SvaramJsonContext.Default.DictationRecord);
        using JsonDocument doc = JsonDocument.Parse(serialized);
        Assert.False(doc.RootElement.TryGetProperty("actionTag", out _));
        Assert.False(doc.RootElement.TryGetProperty("promptTokens", out _));
        Assert.False(doc.RootElement.TryGetProperty("candidateTokens", out _));
        Assert.False(doc.RootElement.TryGetProperty("estimatedCostUSD", out _));
        Assert.False(doc.RootElement.TryGetProperty("stageTimings", out _));

        // UsageEvent fallback when wordCount is missing/0 and audioDurationSeconds > 0
        const string legacyUsageJson = """{"audioDurationSeconds":10.0,"wordCount":0,"unknownFutureField":123}""";
        UsageEvent? usage = JsonSerializer.Deserialize(legacyUsageJson, SvaramJsonContext.Default.UsageEvent);
        Assert.NotNull(usage);
        Assert.Equal(25, usage.WordCount);
        Assert.Equal(GeminiModelInfo.DefaultModelId, usage.ModelStt);
        Assert.Null(usage.ModelRewriter);
        Assert.False(usage.IsPolished);
    }

    /// <summary>Verifies all persisted enums, lists, metadata, explicit nulls, and unknown keys round-trip via SvaramJsonContext.</summary>
    [Fact]
    public void AllEnumsListsAndMetadataRoundTripViaSourceGeneratedContext()
    {
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(mode, SvaramJsonContext.Default.OutputMode);
            Assert.Equal(mode, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.OutputMode));
        }

        foreach (PromptStructurePreset preset in PromptStructurePresetExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(preset, SvaramJsonContext.Default.PromptStructurePreset);
            Assert.Equal(preset, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.PromptStructurePreset));
        }

        foreach (AppearancePreference pref in AppearancePreferenceExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(pref, SvaramJsonContext.Default.AppearancePreference);
            Assert.Equal(pref, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.AppearancePreference));
        }

        foreach (SetupStepID stepId in SetupStepIDExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(stepId, SvaramJsonContext.Default.SetupStepID);
            Assert.Equal(stepId, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.SetupStepID));
        }

        foreach (HubTab tab in HubTabExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(tab, SvaramJsonContext.Default.HubTab);
            Assert.Equal(tab, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.HubTab));
        }

        foreach (HistoryRetentionOption ret in HistoryRetentionOptionExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(ret, SvaramJsonContext.Default.HistoryRetentionOption);
            Assert.Equal(ret, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.HistoryRetentionOption));
        }

        foreach (DictationTarget target in DictationTargetExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(target, SvaramJsonContext.Default.DictationTarget);
            Assert.Equal(target, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.DictationTarget));
        }

        foreach (UsageCurrency currency in UsageCurrencyExtensions.AllCases)
        {
            string json = JsonSerializer.Serialize(currency, SvaramJsonContext.Default.UsageCurrency);
            Assert.Equal(currency, JsonSerializer.Deserialize(json, SvaramJsonContext.Default.UsageCurrency));
        }

        // Lists of DictationRecord and UsageEvent
        DictationRecord rec = DictationRecord.Create(
            durationSeconds: 5.0,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.DefaultModelId,
            targetAppName: "Notes",
            originalTranscript: "hello",
            structuredOutput: "hello",
            latencyMs: 100,
            timestamp: AppleReferenceEpoch);
        List<DictationRecord> recList = [rec];
        string recListJson = JsonSerializer.Serialize(recList, SvaramJsonContext.Default.ListDictationRecord);
        List<DictationRecord>? decodedRecList = JsonSerializer.Deserialize(recListJson, SvaramJsonContext.Default.ListDictationRecord);
        Assert.Equal(recList, decodedRecList);

        UsageEvent ev = new(id: Guid.Parse("11111111-1111-1111-1111-111111111111"), timestamp: AppleReferenceEpoch);
        List<UsageEvent> evList = [ev];
        string evListJson = JsonSerializer.Serialize(evList, SvaramJsonContext.Default.ListUsageEvent);
        List<UsageEvent>? decodedEvList = JsonSerializer.Deserialize(evListJson, SvaramJsonContext.Default.ListUsageEvent);
        Assert.Equal(evList, decodedEvList);

        // GeminiUsageMetadata serialization + explicit null & unknown fields
        GeminiUsageMetadata meta = new(100, 50, 175, 25);
        string metaJson = JsonSerializer.Serialize(meta, SvaramJsonContext.Default.GeminiUsageMetadata);
        Assert.Equal(meta, JsonSerializer.Deserialize(metaJson, SvaramJsonContext.Default.GeminiUsageMetadata));

        const string metaWithNulls = """{"promptTokenCount":null,"candidatesTokenCount":null,"totalTokenCount":null,"thoughtsTokenCount":null,"extra":1}""";
        GeminiUsageMetadata? nullMeta = JsonSerializer.Deserialize(metaWithNulls, SvaramJsonContext.Default.GeminiUsageMetadata);
        Assert.Equal(new GeminiUsageMetadata(0, 0, 0, 0), nullMeta);

        // Explicit nulls & unknown keys in ActiveAppContext, DictationRecord, and UsageEvent
        const string ctxNullsJson = """{"appName":null,"bundleId":null,"category":null,"windowTitle":null,"documentName":null,"selectedText":null,"surroundingText":null,"isSecureField":null,"processIdentifier":null,"extra":{"a":1}}""";
        ActiveAppContext? ctxNulls = JsonSerializer.Deserialize(ctxNullsJson, SvaramJsonContext.Default.ActiveAppContext);
        Assert.Equal(ActiveAppContext.Empty, ctxNulls);

        const string recWithNullsAndExtra = """{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":4.0,"activeMode":"polish","modelId":"gemini-3.5-flash-lite","targetAppName":"Notes","actionTag":null,"targetBundleId":null,"targetAppCategory":null,"windowTitle":null,"documentName":null,"originalTranscript":"test","variants":{"polish":"Test."},"isShowingOriginal":false,"latencyMs":120,"promptTokens":null,"candidateTokens":null,"estimatedCostUSD":null,"stageTimings":null,"futureKey":[1,2]}""";
        DictationRecord? recNulls = JsonSerializer.Deserialize(recWithNullsAndExtra, SvaramJsonContext.Default.DictationRecord);
        Assert.NotNull(recNulls);
        Assert.Null(recNulls.ActionTag);
        Assert.Equal(string.Empty, recNulls.TargetBundleId);

        const string usageNullsJson = """{"id":null,"timestamp":null,"audioDurationSeconds":null,"inputTokens":null,"outputTokens":null,"wordCount":null,"isPolished":null,"modelSTT":null,"modelRewriter":null,"estimatedCostUSD":null,"extra":true}""";
        UsageEvent? usageNulls = JsonSerializer.Deserialize(usageNullsJson, SvaramJsonContext.Default.UsageEvent);
        Assert.NotNull(usageNulls);
        Assert.Equal(0, usageNulls.WordCount);
        Assert.Equal(GeminiModelInfo.DefaultModelId, usageNulls.ModelStt);

        // StudioDraft string serialization
        string draftJson = JsonSerializer.Serialize("नमस्ते 🚀", SvaramJsonContext.Default.String);
        Assert.Equal("नमस्ते 🚀", JsonSerializer.Deserialize(draftJson, SvaramJsonContext.Default.String));
    }

    /// <summary>Verifies custom converters reject malformed tokens, out-of-range timestamps, and invalid values with JsonException.</summary>
    [Theory]
    [InlineData("123")]
    [InlineData("""{"id":123,"timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"bad-guid","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":"bad","durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":1e20,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":"x","activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"nope","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":123,"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{"a":1},"isShowingOriginal":false,"latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":"no","latencyMs":1}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":"bad"}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1,"stageTimings":123}""")]
    [InlineData("""{"id":"11111111-2222-3333-4444-555555555555","timestamp":0,"durationSeconds":1,"activeMode":"direct","modelId":"m","targetAppName":"a","originalTranscript":"x","variants":{},"isShowingOriginal":false,"latencyMs":1,"stageTimings":{"a":"x"}}""")]
    public void InvalidDictationRecordPayloadsThrowJsonException(string json)
    {
        Assert.ThrowsAny<JsonException>(() =>
            JsonSerializer.Deserialize(json, SvaramJsonContext.Default.DictationRecord));
    }

    /// <summary>Verifies non-object and invalid payloads throw JsonException for ActiveAppContext, UsageEvent, GeminiUsageMetadata, and enums.</summary>
    [Fact]
    public void InvalidPayloadsForOtherModelsAndEnumsThrowJsonException()
    {
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize("[]", SvaramJsonContext.Default.ActiveAppContext));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize("""{"appName":123}""", SvaramJsonContext.Default.ActiveAppContext));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize("[]", SvaramJsonContext.Default.UsageEvent));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize("[]", SvaramJsonContext.Default.GeminiUsageMetadata));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize("123", SvaramJsonContext.Default.OutputMode));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.PromptStructurePreset));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.AppearancePreference));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.SetupStepID));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.HubTab));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.HistoryRetentionOption));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.DictationTarget));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize(""" "bad" """, SvaramJsonContext.Default.UsageCurrency));
    }

    /// <summary>Verifies missing required DictationRecord keys and malformed JSON throw JsonException.</summary>
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not-json")]
    [InlineData("""{"id":"00000000-0000-0000-0000-000000000001"}""")]
    public void MalformedOrIncompleteDictationRecordThrowsJsonException(string json)
    {
        Assert.ThrowsAny<JsonException>(() =>
            JsonSerializer.Deserialize(json, SvaramJsonContext.Default.DictationRecord));
    }

    /// <summary>Verifies SvaramJsonContext handles dictionaries and string lists including Unicode.</summary>
    [Fact]
    public void SourceGeneratedContextRoundTripsCollectionsAndUnicode()
    {
        Dictionary<string, string> prompts = new(StringComparer.Ordinal)
        {
            ["polish"] = "नमस्ते తెలుగు 🚀 e\u0301",
            ["formal"] = "Keep exact symbols: <tag> & \"quotes\"",
        };
        string promptsJson = JsonSerializer.Serialize(prompts, SvaramJsonContext.Default.DictionaryStringString);
        Dictionary<string, string>? decodedPrompts = JsonSerializer.Deserialize(promptsJson, SvaramJsonContext.Default.DictionaryStringString);
        Assert.Equal(prompts, decodedPrompts);

        List<string> terms = ["Svaram", "हिन्दी", "తెలుగు", "🚀", "e\u0301"];
        string termsJson = JsonSerializer.Serialize(terms, SvaramJsonContext.Default.ListString);
        List<string>? decodedTerms = JsonSerializer.Deserialize(termsJson, SvaramJsonContext.Default.ListString);
        Assert.Equal(terms, decodedTerms);
    }

    /// <summary>Property test verifying DictationRecord JSON round-trip preserves structural equality and stable re-encoding.</summary>
    [Property(MaxTest = 1000)]
    public void DictationRecordRoundTripPropertyPreservesAllFields(
        Guid id,
        int offsetSeconds,
        byte modeIndex,
        string? modelId,
        string? targetApp,
        string? actionTag,
        string? transcript,
        string? formatted,
        bool isShowingOriginal,
        int latencyMs,
        int? promptTokens,
        int? candidateTokens)
    {
        OutputMode mode = OutputModeExtensions.AllCases[modeIndex % OutputModeExtensions.AllCases.Count];
        long clampedSeconds = Math.Clamp(offsetSeconds, -315_360_000, 315_360_000);
        DateTimeOffset timestamp = AppleReferenceEpoch.AddSeconds(clampedSeconds);

        DictationRecord original = DictationRecord.Create(
            id: id,
            timestamp: timestamp,
            durationSeconds: Math.Abs(latencyMs % 600) + 0.5,
            activeMode: mode,
            modelId: string.IsNullOrEmpty(modelId) ? GeminiModelInfo.DefaultModelId : modelId,
            targetAppName: targetApp ?? string.Empty,
            actionTag: actionTag,
            targetBundleId: "com.example.app",
            targetAppCategory: "General",
            windowTitle: "Title — हिन्दी తెలుగు 🚀",
            documentName: "doc.txt",
            originalTranscript: transcript ?? string.Empty,
            structuredOutput: formatted ?? string.Empty,
            isShowingOriginal: isShowingOriginal,
            latencyMs: Math.Abs(latencyMs),
            promptTokens: promptTokens,
            candidateTokens: candidateTokens,
            estimatedCostUsd: 0.00025,
            stageTimings: new Dictionary<string, int>(StringComparer.Ordinal) { ["model"] = 100, ["total"] = 120 });

        string json1 = JsonSerializer.Serialize(original, SvaramJsonContext.Default.DictationRecord);
        DictationRecord? roundTripped = JsonSerializer.Deserialize(json1, SvaramJsonContext.Default.DictationRecord);
        Assert.NotNull(roundTripped);
        Assert.Equal(original, roundTripped);

        string json2 = JsonSerializer.Serialize(roundTripped, SvaramJsonContext.Default.DictationRecord);
        Assert.Equal(json1, json2);
    }

    /// <summary>Property test verifying UsageEvent JSON round-trip preserves equality.</summary>
    [Property(MaxTest = 1000)]
    public void UsageEventRoundTripPropertyPreservesAllFields(
        Guid id,
        int offsetSeconds,
        int inputTokens,
        int outputTokens,
        int wordCount,
        bool isPolished,
        string? modelRewriter)
    {
        long clampedSeconds = Math.Clamp(offsetSeconds, -315_360_000, 315_360_000);
        UsageEvent original = new(
            id: id,
            timestamp: AppleReferenceEpoch.AddSeconds(clampedSeconds),
            audioDurationSeconds: 12.5,
            inputTokens: Math.Abs(inputTokens % 100_000),
            outputTokens: Math.Abs(outputTokens % 50_000),
            wordCount: Math.Abs(wordCount % 10_000),
            isPolished: isPolished,
            modelStt: GeminiModelInfo.TranscriptionModelId,
            modelRewriter: modelRewriter,
            estimatedCostUsd: 0.00125);

        string json1 = JsonSerializer.Serialize(original, SvaramJsonContext.Default.UsageEvent);
        UsageEvent? decoded = JsonSerializer.Deserialize(json1, SvaramJsonContext.Default.UsageEvent);
        Assert.NotNull(decoded);

        int expectedWords = original.WordCount > 0
            ? original.WordCount
            : Math.Max(1, (int)Math.Round(original.AudioDurationSeconds * 2.5, MidpointRounding.AwayFromZero));
        UsageEvent expected = original with { WordCount = expectedWords };
        Assert.Equal(expected, decoded);

        string json2 = JsonSerializer.Serialize(decoded, SvaramJsonContext.Default.UsageEvent);
        UsageEvent? decoded2 = JsonSerializer.Deserialize(json2, SvaramJsonContext.Default.UsageEvent);
        Assert.Equal(decoded, decoded2);
        Assert.Equal(json2, JsonSerializer.Serialize(decoded2, SvaramJsonContext.Default.UsageEvent));
    }

    /// <summary>Property test verifying ActiveAppContext JSON round-trip preserves equality.</summary>
    [Property(MaxTest = 1000)]
    public void ActiveAppContextRoundTripPropertyPreservesAllFields(
        string? appName,
        string? bundleId,
        string? windowTitle,
        bool isSecureField,
        int pid)
    {
        ActiveAppContext original = new(
            appName: appName ?? "App",
            bundleId: bundleId ?? string.Empty,
            category: "General",
            windowTitle: windowTitle ?? string.Empty,
            documentName: "readme.md",
            selectedText: "नमस्ते",
            surroundingText: "తెలుగు 🚀 e\u0301",
            isSecureField: isSecureField,
            processIdentifier: pid);

        string json1 = JsonSerializer.Serialize(original, SvaramJsonContext.Default.ActiveAppContext);
        ActiveAppContext? decoded = JsonSerializer.Deserialize(json1, SvaramJsonContext.Default.ActiveAppContext);
        Assert.NotNull(decoded);
        Assert.Equal(original, decoded);
    }

    /// <summary>Property test verifying arbitrary string input to JSON decoders only fails with JsonException and never crashes.</summary>
    [Property(MaxTest = 1000)]
    public void ArbitraryJsonInputOnlyThrowsJsonException(string? rawJson)
    {
        string safe = rawJson ?? string.Empty;
        try
        {
            _ = JsonSerializer.Deserialize(safe, SvaramJsonContext.Default.DictationRecord);
        }
        catch (JsonException)
        {
            // Expected for invalid JSON or missing required fields
        }

        try
        {
            _ = JsonSerializer.Deserialize(safe, SvaramJsonContext.Default.UsageEvent);
        }
        catch (JsonException)
        {
            // Expected for invalid JSON
        }
    }

    private static void AssertJsonElementsSemanticallyEqual(JsonElement expected, JsonElement actual, string path)
    {
        Assert.True(
            expected.ValueKind == actual.ValueKind,
            $"At {path}: expected kind {expected.ValueKind}, got {actual.ValueKind}.");

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                Dictionary<string, JsonElement> expProps = expected.EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                Dictionary<string, JsonElement> actProps = actual.EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                Assert.Equal(expProps.Keys.OrderBy(k => k, StringComparer.Ordinal), actProps.Keys.OrderBy(k => k, StringComparer.Ordinal));
                foreach (string key in expProps.Keys)
                {
                    AssertJsonElementsSemanticallyEqual(expProps[key], actProps[key], $"{path}.{key}");
                }

                break;

            case JsonValueKind.Array:
                JsonElement[] expArr = expected.EnumerateArray().ToArray();
                JsonElement[] actArr = actual.EnumerateArray().ToArray();
                Assert.Equal(expArr.Length, actArr.Length);
                for (int i = 0; i < expArr.Length; i++)
                {
                    AssertJsonElementsSemanticallyEqual(expArr[i], actArr[i], $"{path}[{i}]");
                }

                break;

            case JsonValueKind.String:
                Assert.Equal(expected.GetString(), actual.GetString());
                break;

            case JsonValueKind.Number:
                Assert.Equal(expected.GetDouble(), actual.GetDouble(), 1e-15);
                Assert.Equal(expected.GetRawText().Contains('.', StringComparison.Ordinal), actual.GetRawText().Contains('.', StringComparison.Ordinal));
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
                Assert.Equal(expected.GetBoolean(), actual.GetBoolean());
                break;
        }
    }
}
