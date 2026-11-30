using System.Globalization;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies ResponseParser envelope recovery, legacy tags, status formatting, and edge cases.</summary>
public sealed class ResponseParserTests
{
    /// <summary>Ports Swift fenced JSON, truncated/escaped JSON recovery, [SILENT], and literal JSON pass-through assertions.</summary>
    [Fact]
    [Trait("Parity", "PromptBuilderAndSanitizerTests.parsingAndRecovery")]
    public void ParsingAndRecoveryMatchesMacOS()
    {
        const string fencedValid = """
            ```json
            {
              "original_transcript": "um build an auth service in swift",
              "decision": "Structured Prompt",
              "formatted_text": "**Context & Goal:** Build an authentication service in Swift."
            }
            ```
            """;
        SinglePassResult parsedFenced = ResponseParser.ParseResponse(
            rawText: fencedValid,
            appName: "Antigravity",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("um build an auth service in swift", parsedFenced.OriginalTranscript);
        Assert.Equal("Structured Prompt", parsedFenced.ActionTag);
        Assert.Equal("Context & Goal: Build an authentication service in Swift.", parsedFenced.StructuredOutput);
        Assert.DoesNotContain("```", parsedFenced.StructuredOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("**", parsedFenced.StructuredOutput, StringComparison.Ordinal);

        const string truncatedEnvelope = """
            {"original_transcript": "long speech about database migrations", "decision": "Structured Prompt", "formatted_text": "Line 1 with \"quotes\" and unicode \u003cTag\u003e\nLine 2 continues
            """;
        SinglePassResult parsedTruncated = ResponseParser.ParseResponse(
            rawText: truncatedEnvelope,
            appName: "Antigravity",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("long speech about database migrations", parsedTruncated.OriginalTranscript);
        Assert.Equal("Structured Prompt", parsedTruncated.ActionTag);
        Assert.Equal("Line 1 with \"quotes\" and unicode <Tag>\nLine 2 continues", parsedTruncated.StructuredOutput);
        Assert.DoesNotContain("\"formatted_text\"", parsedTruncated.StructuredOutput, StringComparison.Ordinal);

        string strippedTruncated = ResponseParser.StripJSONArtifactsIfNeeded(truncatedEnvelope);
        Assert.Equal("Line 1 with \"quotes\" and unicode <Tag>\nLine 2 continues", strippedTruncated);

        const string escapedNeedleTruncated = "{\"decision\":\"Debug Brief\",\"original_transcript\":\"say \\\"formatted_text\\\": \\\"spoof\\\" then real text\",\"formatted_text\":\"Real output line 1\\nReal output line 2";
        SinglePassResult escapedRecovered = ResponseParser.ParseResponse(
            rawText: escapedNeedleTruncated,
            appName: "Cursor",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("Real output line 1\nReal output line 2", escapedRecovered.StructuredOutput);

        const string dictatedJson = "{\"port\": 8080, \"host\": \"localhost\"}";
        SinglePassResult parsedDictated = ResponseParser.ParseResponse(
            rawText: dictatedJson,
            appName: "Cursor",
            fallbackMode: OutputMode.Direct);
        Assert.Equal(dictatedJson, parsedDictated.StructuredOutput);
        Assert.Equal(dictatedJson, ResponseParser.StripJSONArtifactsIfNeeded(dictatedJson));

        const string directLiteral = "Line 1: configure port\n[DECISION: Keep]\nORIGINAL: keep this";
        Assert.Equal(
            directLiteral,
            ResponseParser.ParseResponse(rawText: directLiteral, appName: "Terminal", fallbackMode: OutputMode.Direct).StructuredOutput);

        const string userProseLines = "Line 1: Deploy build\nLine 2: Verify smoke test";
        Assert.Equal(
            userProseLines,
            ResponseParser.ParseResponse(rawText: userProseLines, appName: "Notes", fallbackMode: OutputMode.Polish).StructuredOutput);

        Assert.Equal(string.Empty, ResponseParser.StripJSONArtifactsIfNeeded("[SILENT]"));
        SinglePassResult emptyParsed = ResponseParser.ParseResponse(
            rawText: "{\"original_transcript\": \"\", \"decision\": \"Polished Speech\", \"formatted_text\": \"\"}",
            appName: "Notes",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("No speech detected", emptyParsed.DisplayStatus);
        Assert.Equal(string.Empty, emptyParsed.OriginalTranscript);
        Assert.Equal(string.Empty, emptyParsed.StructuredOutput);

        const string templateLeak = """
            Line 1: [ORIGINAL: this is verbatim speech]
            Line 2: [DECISION: Direct]
            this is verbatim speech
            """;
        SinglePassResult leakParsed = ResponseParser.ParseResponse(
            rawText: templateLeak,
            appName: "Notes",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("this is verbatim speech", leakParsed.StructuredOutput);
    }

    /// <summary>Ports Swift intent displayStatus formatting and verifies clean labels without exclamation or emoji.</summary>
    [Fact]
    [Trait("Parity", "PromptBuilderAndSanitizerTests.xmlInjectionDefenseAndIntentRouting")]
    public void IntentStatusFormattingMatchesMacOS()
    {
        (string Tag, string App, string ExpectedStatus)[] intentCases =
        [
            ("Agent Directive", "Antigravity", "Antigravity • Agent Directive"),
            ("Clean Question", "Antigravity", "Antigravity • Clean Question"),
            ("Debug Brief", "Antigravity", "Antigravity • Debug Brief"),
            ("Code Review", "Cursor", "Cursor • Code Review"),
            ("Agent Spec", "Antigravity", "Antigravity • Agent Spec"),
            ("Architecture Plan", "Cursor", "Cursor • Architecture Plan"),
            ("Structured Notes", "Notion", "Notion • Structured Notes"),
            ("Chat Message", "Slack", "Slack • Chat Message"),
            ("Executive Email", "Mail", "Mail • Executive Email"),
            ("Polished Speech", "Notes", "Notes • Polished Speech"),
            ("Direct", "Cursor", "Cursor • Direct Transcript"),
            ("Direct Transcript", "Cursor", "Cursor • Direct Transcript"),
            ("Chat Message", string.Empty, "Chat Message"),
        ];

        foreach ((string tag, string app, string expectedStatus) in intentCases)
        {
            string json = "{\"original_transcript\":\"hello\",\"decision\":\"" + tag + "\",\"formatted_text\":\"Output text\"}";
            SinglePassResult res = ResponseParser.ParseResponse(
                rawText: json,
                appName: app,
                fallbackMode: OutputMode.SmartContextual);

            Assert.Equal(expectedStatus, res.DisplayStatus);
            Assert.DoesNotContain("!", res.DisplayStatus, StringComparison.Ordinal);
            Assert.False(ContainsEmojiPresentation(res.DisplayStatus));
        }
    }

    /// <summary>Verifies empty input, whitespace input, non-string JSON fields, escape sequences, Unicode, and large inputs.</summary>
    [Fact]
    public void EdgeCasesUnicodeEscapesCrlfAndMaxSizesWorkIdenticallyToSwift()
    {
        SinglePassResult blank = ResponseParser.ParseResponse("   \r\n\t ", appName: "Slack", fallbackMode: OutputMode.Polish);
        Assert.Equal(string.Empty, blank.OriginalTranscript);
        Assert.Equal(string.Empty, blank.StructuredOutput);
        Assert.Equal("Polish", blank.ActionTag);
        Assert.Equal("Polished and pasted", blank.DisplayStatus);

        // Decision-only envelope activates only for non-Direct modes.
        SinglePassResult decisionOnlySmart = ResponseParser.ParseResponse(
            "{\"decision\":\"Chat Message\"}",
            appName: "Slack",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("Chat Message", decisionOnlySmart.ActionTag);
        Assert.Equal("No speech detected", decisionOnlySmart.DisplayStatus);

        SinglePassResult decisionOnlyDirect = ResponseParser.ParseResponse(
            "{\"decision\":\"Chat Message\"}",
            appName: "Slack",
            fallbackMode: OutputMode.Direct);
        Assert.Equal("{\"decision\":\"Chat Message\"}", decisionOnlyDirect.StructuredOutput);
        Assert.Equal("Direct Transcript", decisionOnlyDirect.ActionTag);

        // Non-string envelope fields coerce to empty without crashing.
        SinglePassResult nonStringFields = ResponseParser.ParseResponse(
            "{\"original_transcript\":123,\"decision\":null,\"formatted_text\":[\"x\"]}",
            appName: "Notes",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("No speech detected", nonStringFields.DisplayStatus);
        Assert.Equal("Smart Contextual", nonStringFields.ActionTag);

        // Truncated recovery handles \b, \f, \r, \t, \/, lone surrogate \uD800, invalid \uZZ, unknown \q, trailing ```.
        const string truncatedEscapes =
            "{\"original_transcript\":\"hi\",\"formatted_text\":\"A\\bB\\fC\\rD\\tE\\/F\\uD800G\\uZZH\\qI\\n```";
        SinglePassResult recoveredEscapes = ResponseParser.ParseResponse(
            truncatedEscapes,
            appName: "Notes",
            fallbackMode: OutputMode.SmartContextual);
        Assert.Equal("A\bB\fC\rD\tE/FuD800GuZZHqI", recoveredEscapes.StructuredOutput);

        // CRLF legacy lines, empty ORIGINAL: (kept as content line like Swift), Line 3+: template leak, and StripJSONArtifactsIfNeeded fallback.
        const string crlfLegacy =
            "Line 3+: [Structured output]\r\nORIGINAL:   \r\nORIGINAL: नमस्ते తెలుగు 🚀\r\nDECISION: Custom Tag]\r\nBody line";
        SinglePassResult legacyRes = ResponseParser.ParseResponse(
            crlfLegacy,
            appName: "  Notes  ",
            fallbackMode: OutputMode.Polish);
        Assert.Equal("नमस्ते తెలుగు 🚀", legacyRes.OriginalTranscript);
        Assert.Equal("Custom Tag", legacyRes.ActionTag);
        Assert.Equal("ORIGINAL:   \n\n\n\nBody line", legacyRes.StructuredOutput);
        Assert.Equal("Notes • Custom Tag", legacyRes.DisplayStatus);

        // Unmodified untrimmed pass-through for non-envelope strings in StripJSONArtifactsIfNeeded.
        const string untrimmed = "  plain text  ";
        Assert.Equal(untrimmed, ResponseParser.StripJSONArtifactsIfNeeded(untrimmed));
        Assert.Equal(string.Empty, ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"\"}"));
        Assert.Equal("fallback", ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"fallback\",\"formatted_text\":\"\"}"));
        Assert.Equal("trunc", ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"trunc\",\"formatted_text\":\""));
        Assert.Equal(string.Empty, ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"  \",\"formatted_text\":\""));

        // 16k Unicode payload stays intact without truncation or throwing.
        string bigBody = string.Concat(Enumerable.Repeat("नमस्ते తెలుగు 🚀 e\u0301 ", 700));
        string bigEnvelope = "{\"original_transcript\":\"speech\",\"decision\":\"Polished Speech\",\"formatted_text\":\"" + bigBody + "\"}";
        SinglePassResult bigResult = ResponseParser.ParseResponse(bigEnvelope, fallbackMode: OutputMode.SmartContextual);
        Assert.Equal(bigBody.Trim(), bigResult.StructuredOutput);

        // Null defensive arguments, truncated formatted-only / original-only envelopes, key-scanning edge cases, and hex branches.
        SinglePassResult nullResult = ResponseParser.ParseResponse(null!, null!, OutputMode.Direct, null, null!);
        Assert.Equal(new SinglePassResult(null!, null!, OutputMode.Direct.GetTitle(), OutputMode.Direct.GetCompletedStatusText()), nullResult);
        SinglePassResult allNullResult = new(null!, null!, null!, null!);
        Assert.Equal(string.Empty, allNullResult.ActionTag);
        Assert.Equal(string.Empty, allNullResult.DisplayStatus);
        Assert.Equal(string.Empty, ResponseParser.StripJSONArtifactsIfNeeded(null!));

        SinglePassResult startsAtZeroWithBrace = ResponseParser.ParseResponse("\"formatted_text\":\"hi\" {");
        Assert.Equal("hi", startsAtZeroWithBrace.StructuredOutput);

        SinglePassResult truncFmtOnly = ResponseParser.ParseResponse("{\"formatted_text\":   \"only fmt\\u0041\\u003C\\u+00A\\u123");
        Assert.Equal("only fmtA<\nu123", truncFmtOnly.StructuredOutput);
        Assert.Equal("only fmtA<\nu123", truncFmtOnly.OriginalTranscript);

        SinglePassResult truncOrigOnly = ResponseParser.ParseResponse("{\"original_transcript\":\"only orig");
        Assert.Equal("only orig", truncOrigOnly.OriginalTranscript);
        Assert.Equal("only orig", truncOrigOnly.StructuredOutput);

        SinglePassResult keyScanEdges = ResponseParser.ParseResponse(
            "{\"note\":\"\\\"formatted_text\\\": \\\"x\\\" \\\"formatted_text\":123 \\\\\"formatted_text\" , \"formatted_text\": 123,\"formatted_text\"   :   \"winner");
        Assert.Equal("winner", keyScanEdges.StructuredOutput);

        SinglePassResult truncAtWhitespace = ResponseParser.ParseResponse("{\"formatted_text\"   ");
        Assert.Equal("{\"formatted_text\"", truncAtWhitespace.StructuredOutput);

        SinglePassResult truncAfterColonWhitespace = ResponseParser.ParseResponse("{\"formatted_text\":   ");
        Assert.Equal("{\"formatted_text\":", truncAfterColonWhitespace.StructuredOutput);

        SinglePassResult hexBounds = ResponseParser.ParseResponse("{\"formatted_text\":\"\\u00/1 \\u00zz \\u00ZZ \\u00ab");
        Assert.Equal("u00/1 u00zz u00ZZ «", hexBounds.StructuredOutput);

        Assert.Equal("ok", ResponseParser.StripJSONArtifactsIfNeeded("{\"formatted_text\":\"ok\"}"));
        Assert.Equal("only orig", ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"only orig\"}"));
    }

    private static bool ContainsEmojiPresentation(string text)
    {
        StringInfo info = new(text);
        int elementCount = info.LengthInTextElements;
        for (int i = 0; i < elementCount; i++)
        {
            string element = StringInfo.GetNextTextElement(text, i);
            if (element.Length >= 2 && char.IsSurrogatePair(element, 0))
            {
                return true;
            }
        }

        return false;
    }
}
