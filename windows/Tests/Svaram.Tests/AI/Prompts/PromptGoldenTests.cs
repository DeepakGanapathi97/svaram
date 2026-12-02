using System.Text.Json;
using Svaram.AI.Prompts;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.AI.Prompts;

/// <summary>Verifies all 2,976 macOS prompt goldens match C# systemInstruction and userText byte-for-byte.</summary>
public sealed class PromptGoldenTests
{
    /// <summary>Asserts every case in prompts.json.gz matches macOS SmartPromptBuilder and UserTurnBuilder byte-for-byte.</summary>
    [Fact]
    [Trait("Parity", "PromptGoldenExportTests.exportGoldens")]
    public void PromptGoldensMatchMacOSByteForByte()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("prompts.json.gz");
        JsonElement[] cases = doc.RootElement.EnumerateArray().ToArray();
        Assert.Equal(2976, cases.Length);

        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (JsonElement item in cases)
        {
            string caseId = item.GetProperty("id").GetString()!;
            Assert.True(ids.Add(caseId), $"Duplicate golden case id '{caseId}'.");

            string kind = item.GetProperty("kind").GetString()!;
            JsonElement paramEl = item.GetProperty("params");
            string expectedSystem = item.GetProperty("systemInstruction").GetString()!;
            string expectedUser = item.GetProperty("userText").GetString()!;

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

            string actualSystem;
            string actualUser;

            switch (kind)
            {
                case "dictate":
                {
                    string modeRaw = paramEl.GetProperty("mode").GetString()!;
                    Assert.True(OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode), $"Case '{caseId}': unknown mode '{modeRaw}'.");
                    bool skipPolishing = paramEl.GetProperty("skipPolishing").GetBoolean();
                    string customInstruction = paramEl.GetProperty("customInstruction").GetString()!;
                    double? audioDurationSeconds = paramEl.TryGetProperty("audioDurationSeconds", out JsonElement durEl) && durEl.ValueKind != JsonValueKind.Null
                        ? durEl.GetDouble()
                        : null;

                    actualSystem = SmartPromptBuilder.BuildSystemInstruction(
                        mode: mode,
                        skipPolishing: skipPolishing,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        customInstruction: customInstruction,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona,
                        sourceText: null,
                        audioDurationSeconds: audioDurationSeconds);
                    actualUser = UserTurnBuilder.DictationUserText(isSmartOrStyled: mode != OutputMode.Direct && !skipPolishing);
                    break;
                }

                case "smart_transform":
                {
                    string sourceText = paramEl.GetProperty("sourceText").GetString()!;
                    actualSystem = SmartPromptBuilder.BuildSystemInstruction(
                        mode: OutputMode.SmartContextual,
                        skipPolishing: false,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona,
                        sourceText: sourceText);
                    actualUser = UserTurnBuilder.SmartTransformUserText(sourceText);
                    break;
                }

                case "transform":
                {
                    string modeRaw = paramEl.GetProperty("mode").GetString()!;
                    Assert.True(OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode), $"Case '{caseId}': unknown mode '{modeRaw}'.");
                    string customInstruction = paramEl.GetProperty("customInstruction").GetString()!;
                    string sourceText = paramEl.GetProperty("sourceText").GetString()!;

                    actualSystem = SmartPromptBuilder.BuildTextTransformSystemInstruction(
                        targetMode: mode,
                        customSystemInstruction: customInstruction,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: includeCursorContext,
                        enableDynamicPersona: enableDynamicPersona,
                        sourceText: sourceText);
                    actualUser = UserTurnBuilder.TransformUserText(mode, sourceText);
                    break;
                }

                default:
                    Assert.Fail($"Case '{caseId}': unexpected golden kind '{kind}'.");
                    return;
            }

            AssertOrdinalEqual(expectedSystem, actualSystem, caseId, "systemInstruction");
            AssertOrdinalEqual(expectedUser, actualUser, caseId, "userText");
        }
    }

    private static void AssertOrdinalEqual(string expected, string actual, string caseId, string fieldName)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        int minLen = Math.Min(expected.Length, actual.Length);
        int firstDiff = minLen;
        for (int i = 0; i < minLen; i++)
        {
            if (expected[i] != actual[i])
            {
                firstDiff = i;
                break;
            }
        }

        int ctxStart = Math.Max(0, firstDiff - 60);
        int expLen = Math.Min(120, expected.Length - ctxStart);
        int actLen = Math.Min(120, actual.Length - ctxStart);
        string expectedSnippet = ctxStart < expected.Length ? expected.Substring(ctxStart, expLen) : "<EOF>";
        string actualSnippet = ctxStart < actual.Length ? actual.Substring(ctxStart, actLen) : "<EOF>";

        Assert.Fail(
            $"Case '{caseId}' mismatch in {fieldName} at UTF-16 index {firstDiff} " +
            $"(expected len={expected.Length}, actual len={actual.Length}). " +
            $"Expected snippet='{expectedSnippet}', Actual snippet='{actualSnippet}'.");
    }
}
