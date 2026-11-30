using System.Text.Json;
using Svaram.AI;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies all 3,032 macOS post-processing goldens for ResponseParser, ContentFidelityGuard, and OutputCleanup.</summary>
public sealed class PostProcessingGoldenTests
{
    /// <summary>Asserts every case in post-processing.json matches macOS byte-for-byte across parse, fidelity fallback, and final sanitize.</summary>
    [Fact]
    [Trait("Parity", "WindowsGoldenExportTests.buildPostProcessingPayload")]
    public void PostProcessingGoldensMatchMacOSByteForByte()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("post-processing.json.gz");
        JsonElement[] cases = doc.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(3032, cases.Length);

        foreach (JsonElement item in cases)
        {
            string caseId = item.GetProperty("id").GetString()!;
            string rawText = item.GetProperty("rawText").GetString()!;
            string modeRaw = item.GetProperty("mode").GetString()!;
            Assert.True(
                OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode),
                $"Case '{caseId}': unknown mode '{modeRaw}'.");

            string appContextJson = item.GetProperty("appContext").GetRawText();
            ActiveAppContext? appContext = JsonSerializer.Deserialize(appContextJson, SvaramJsonContext.Default.ActiveAppContext);
            Assert.NotNull(appContext);

            string customInstruction = item.GetProperty("customInstruction").GetString()!;
            JsonElement explicitEl = item.GetProperty("isCustomInstructionExplicit");
            bool? isCustomInstructionExplicit = explicitEl.ValueKind == JsonValueKind.Null
                ? null
                : explicitEl.GetBoolean();

            JsonElement expected = item.GetProperty("expected");
            string expectedOriginal = expected.GetProperty("originalTranscript").GetString()!;
            string expectedStructured = expected.GetProperty("structuredOutput").GetString()!;
            string expectedActionTag = expected.GetProperty("actionTag").GetString()!;
            string expectedDisplayStatus = expected.GetProperty("displayStatus").GetString()!;
            string expectedFinal = item.GetProperty("expectedFinal").GetString()!;
            bool expectedFallback = item.GetProperty("expectedFallback").GetBoolean();

            string appName = string.IsNullOrEmpty(appContext.AppName) ? "Active App" : appContext.AppName;

            SinglePassResult parsed = ResponseParser.ParseResponse(
                rawText: rawText,
                appName: appName,
                fallbackMode: mode,
                appContext: appContext,
                customInstruction: customInstruction,
                isCustomInstructionExplicit: isCustomInstructionExplicit);

            AssertOrdinalEqual(expectedOriginal, parsed.OriginalTranscript, caseId, nameof(SinglePassResult.OriginalTranscript));
            AssertOrdinalEqual(expectedStructured, parsed.StructuredOutput, caseId, nameof(SinglePassResult.StructuredOutput));
            AssertOrdinalEqual(expectedActionTag, parsed.ActionTag, caseId, nameof(SinglePassResult.ActionTag));
            AssertOrdinalEqual(expectedDisplayStatus, parsed.DisplayStatus, caseId, nameof(SinglePassResult.DisplayStatus));

            bool actualFallback = ContentFidelityGuard.ShouldFallBack(
                parsed.OriginalTranscript,
                parsed.StructuredOutput,
                mode);
            Assert.True(
                expectedFallback == actualFallback,
                $"Case '{caseId}' fallback mismatch: expected {expectedFallback}, got {actualFallback}.");

            string actualFinal = OutputCleanup.SanitizeFinalOutput(
                parsed.StructuredOutput,
                mode: mode,
                appContext: appContext,
                customInstruction: customInstruction,
                isCustomInstructionExplicit: null,
                spokenOrSourceText: parsed.OriginalTranscript);

            AssertOrdinalEqual(expectedFinal, actualFinal, caseId, "expectedFinal");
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

        string expectedChar = firstDiff < expected.Length
            ? $"U+{(int)expected[firstDiff]:X4}"
            : "<EOF>";
        string actualChar = firstDiff < actual.Length
            ? $"U+{(int)actual[firstDiff]:X4}"
            : "<EOF>";

        Assert.Fail(
            $"Case '{caseId}' mismatch in {fieldName} at UTF-16 index {firstDiff} " +
            $"(expected len={expected.Length} [{expectedChar}], actual len={actual.Length} [{actualChar}]). " +
            $"Expected='{expected}', Actual='{actual}'.");
    }
}
