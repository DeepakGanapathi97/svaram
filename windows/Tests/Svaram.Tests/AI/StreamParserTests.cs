using System.Text;
using System.Text.Json;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies GeminiStreamParser chunk parsing, usage metadata, decision tag extraction, errors, and secret redaction.</summary>
public sealed class StreamParserTests
{
    /// <summary>Ports Swift candidate JSON parsing, thought part exclusion, usage extraction, and error message redaction.</summary>
    [Fact]
    [Trait("Parity", "GeminiServiceTests.geminiVerifyAudioAndFallback")]
    public void CandidateJsonThoughtFilteringAndErrorExtractionMatchMacOS()
    {
        const string jsonStr = "{\"original_transcript\":\"hello world\",\"decision\":\"Clean Question\",\"formatted_text\":\"Hello world?\"}";
        byte[] candidateBytes = MakeCandidateJson(jsonStr, promptTokens: 512, candidateTokens: 32, includeThought: true);

        (string text, string rawJoined, GeminiUsageMetadata? usage) = GeminiStreamParser.ParseCandidatesAndUsage(candidateBytes);
        Assert.Equal(jsonStr, text);
        Assert.Equal(jsonStr, rawJoined);
        Assert.DoesNotContain("INTERNAL_THOUGHT_LEAK", rawJoined, StringComparison.Ordinal);
        Assert.NotNull(usage);
        Assert.Equal(512, usage.PromptTokenCount);
        Assert.Equal(32, usage.CandidatesTokenCount);
        Assert.Equal(544, usage.TotalTokenCount);

        byte[] invalidKeyErr = Encoding.UTF8.GetBytes("{\"error\":{\"message\":\"API key not valid\"}}");
        Assert.Equal("API key not valid", GeminiStreamParser.ExtractErrorMessage(invalidKeyErr));
    }

    /// <summary>Ports Swift multi-chunk SSE whitespace preservation, thoughts tokens, split decision tag, and secret redaction.</summary>
    [Fact]
    [Trait("Parity", "GeminiServiceTests.sseStreamingAndVercelProxy")]
    public void SseMultiChunkWhitespaceDecisionTagAndSecretRedactionMatchMacOS()
    {
        (string Text, bool IncludeThought)[] chunks =
        [
            ("{\"original_transcript\":\"deploy", true),
            (" ", false),
            ("voice\",\"decision\":\"Agent Directive\"", false),
            (",\"formatted_text\":\"Run unit tests now.\"}", true),
        ];

        List<string> rawParts = [];
        StringBuilder accumulated = new();
        GeminiUsageMetadata? lastUsage = null;
        string? detectedDecision = null;

        for (int i = 0; i < chunks.Length; i++)
        {
            byte[] chunkBytes = MakeCandidateJson(
                chunks[i].Text,
                promptTokens: 310,
                candidateTokens: 52,
                thoughtsTokens: 9,
                includeThought: chunks[i].IncludeThought,
                includeUsage: i == chunks.Length - 1);

            (_, string rawJoined, GeminiUsageMetadata? chunkUsage) = GeminiStreamParser.ParseCandidatesAndUsage(chunkBytes);
            if (chunkUsage is not null)
            {
                lastUsage = chunkUsage;
            }

            if (rawJoined.Length > 0)
            {
                rawParts.Add(rawJoined);
                accumulated.Append(rawJoined);
                detectedDecision ??= GeminiStreamParser.ExtractCompletedDecisionTag(accumulated.ToString());
            }
        }

        string joined = string.Concat(rawParts);
        Assert.Equal(
            "{\"original_transcript\":\"deploy voice\",\"decision\":\"Agent Directive\",\"formatted_text\":\"Run unit tests now.\"}",
            joined);
        Assert.Equal("Agent Directive", detectedDecision);
        Assert.NotNull(lastUsage);
        Assert.Equal(310, lastUsage.PromptTokenCount);
        Assert.Equal(52, lastUsage.CandidatesTokenCount);
        Assert.Equal(9, lastUsage.ThoughtsTokenCount);
        Assert.Equal(61, lastUsage.BillableOutputTokenCount);

        byte[] leakyErr = Encoding.UTF8.GetBytes(
            "{\"error\":{\"message\":\"API key not valid for ?key=AIzaSyLeakySecret999 and AIzaSySecondLeak888\"}}");
        string? redacted = GeminiStreamParser.ExtractErrorMessage(leakyErr);
        Assert.NotNull(redacted);
        Assert.DoesNotContain("AIzaSyLeakySecret999", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("AIzaSySecondLeak888", redacted, StringComparison.Ordinal);
        Assert.Contains("?key=[REDACTED]", redacted, StringComparison.Ordinal);
        Assert.Contains("[REDACTED_API_KEY]", redacted, StringComparison.Ordinal);
    }

    /// <summary>Verifies multiple parts per chunk, usage-only final chunks, thoughts token fallback, and split decision tags.</summary>
    [Fact]
    public void MultiplePartsUsageOnlyFinalChunkThoughtsTokensAndSplitDecisionTagsWorkCorrectly()
    {
        // Chunk with multiple non-thought and thought parts preserves internal spaces across parts.
        const string multiPartChunk = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "thought": true, "text": "hidden reasoning 1" },
                      { "text": "  hello " },
                      { "thought": false, "text": "नमस्ते " },
                      { "thought": true, "text": "hidden reasoning 2" },
                      { "text": "తెలుగు 🚀  " }
                    ]
                  }
                }
              ]
            }
            """;

        (string trimmed, string rawJoined, GeminiUsageMetadata? noUsage) = GeminiStreamParser.ParseCandidatesAndUsage(multiPartChunk);
        Assert.Equal("hello नमस्ते తెలుగు 🚀", trimmed);
        Assert.Equal("  hello नमस्ते తెలుగు 🚀  ", rawJoined);
        Assert.Null(noUsage);

        // Usage-only final chunk (no candidates) returns empty text and full usage including thoughtsTokens fallback total.
        const string usageOnlyChunk = """
            {
              "usageMetadata": {
                "promptTokenCount": 420,
                "candidatesTokenCount": 65,
                "thoughtsTokenCount": 15
              }
            }
            """;
        (string emptyText, string emptyRaw, GeminiUsageMetadata? finalUsage) = GeminiStreamParser.ParseCandidatesAndUsage(usageOnlyChunk);
        Assert.Equal(string.Empty, emptyText);
        Assert.Equal(string.Empty, emptyRaw);
        Assert.NotNull(finalUsage);
        Assert.Equal(420, finalUsage.PromptTokenCount);
        Assert.Equal(65, finalUsage.CandidatesTokenCount);
        Assert.Equal(15, finalUsage.ThoughtsTokenCount);
        Assert.Equal(500, finalUsage.TotalTokenCount);
        Assert.Equal(80, finalUsage.BillableOutputTokenCount);

        // Decision tag split at every character boundary across streaming chunks.
        const string fullStream = "{\"original_transcript\":\"hi\",\"decision\": \"Debug \\\"Brief\\\" 🚀\",\"formatted_text\":\"ok\"}";
        int closeQuoteIdx = fullStream.IndexOf("Brief\\\" 🚀\"", StringComparison.Ordinal) + "Brief\\\" 🚀".Length;
        for (int split = 0; split < fullStream.Length; split++)
        {
            string prefix = fullStream[..split];
            string? tag = GeminiStreamParser.ExtractCompletedDecisionTag(prefix);
            if (split <= closeQuoteIdx)
            {
                Assert.Null(tag);
            }
            else
            {
                Assert.Equal("Debug \"Brief\" 🚀", tag);
            }
        }

        // Empty or whitespace-only decision tag returns null.
        Assert.Null(GeminiStreamParser.ExtractCompletedDecisionTag("{\"decision\":\"   \n  \"}"));
        Assert.Null(GeminiStreamParser.ExtractCompletedDecisionTag("{\"decision\": 123}"));
        Assert.Null(GeminiStreamParser.ExtractCompletedDecisionTag("{\"decision\" \"nope\"}"));
        Assert.Null(GeminiStreamParser.ExtractCompletedDecisionTag(string.Empty));
    }

    /// <summary>Verifies every Gemini and Svaram Cloud proxy error JSON shape from backend/README.md plus invalid payloads.</summary>
    [Fact]
    public void BackendErrorShapesAndInvalidPayloadsAreParsedAndRedacted()
    {
        (int Code, string Status, string Message)[] proxyErrors =
        [
            (400, "INVALID_ARGUMENT", "streamGenerateContent requires alt=sse."),
            (401, "UNAUTHENTICATED", "Missing or invalid X-Svaram-Client-Key header."),
            (403, "PERMISSION_DENIED", "Model is not allowed. This proxy serves only gemini-3.5-flash-lite."),
            (403, "ACCOUNT_PENDING", "Your account is waiting for approval."),
            (403, "ACCOUNT_RESTRICTED", "Your account is paused. Contact support."),
            (404, "NOT_FOUND", "This proxy path is not allowed."),
            (405, "METHOD_NOT_ALLOWED", "Use POST for streamGenerateContent."),
            (413, "INVALID_ARGUMENT", "Request body exceeds 8388608 bytes."),
            (415, "INVALID_ARGUMENT", "Content-Type must be application/json."),
            (429, "RESOURCE_EXHAUSTED", "Too many requests. Try again shortly."),
            (429, "DAILY_LIMIT_REACHED", "You have reached today's dictation limit. It resets at midnight IST."),
            (500, "INTERNAL", "The proxy is not configured with a Gemini API key."),
            (502, "BAD_GATEWAY", "The proxy could not reach Gemini."),
        ];

        foreach ((int code, string status, string message) in proxyErrors)
        {
            string json = JsonSerializer.Serialize(new { error = new { code, message, status } });
            Assert.Equal(message, GeminiStreamParser.ExtractErrorMessage(json));
        }

        // Top-level message fallback.
        Assert.Equal("Top level error", GeminiStreamParser.ExtractErrorMessage("{\"message\":\"Top level error\"}"));

        // JSON object without message or error.message returns null.
        Assert.Null(GeminiStreamParser.ExtractErrorMessage("{\"code\":500}"));
        Assert.Null(GeminiStreamParser.ExtractErrorMessage("{\"error\":{\"code\":500}}"));

        // Non-JSON plain text returns redacted text; empty bytes return empty string; invalid UTF-8 bytes return null.
        Assert.Equal("Upstream fail &key=[REDACTED]", GeminiStreamParser.ExtractErrorMessage("Upstream fail &key=secret123"));
        Assert.Equal(string.Empty, GeminiStreamParser.ExtractErrorMessage(ReadOnlySpan<byte>.Empty));
        Assert.Null(GeminiStreamParser.ExtractErrorMessage(new byte[] { 0xFF, 0xFE, 0x80 }));

        // Malformed / non-object chunk inputs never throw.
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage(ReadOnlySpan<byte>.Empty));
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage("[]"u8));
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage("{\"a\":1} trailing"u8));
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage("[]"));
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage("{bad json"));
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage("{\"candidates\":[123]}"));
        Assert.Equal(("ok", "ok", null), GeminiStreamParser.ParseCandidatesAndUsage("{\"candidates\":[{\"content\":{\"parts\":[123,{\"thought\":false},{\"text\":456},{\"text\":\"ok\"}]}}]}"));
        Assert.Equal("{bad", GeminiStreamParser.ExtractErrorMessage("{bad"u8));
        Assert.Equal("   ", GeminiStreamParser.ExtractErrorMessage("   "u8));
        Assert.Equal("[]", GeminiStreamParser.ExtractErrorMessage("[]"u8));
        (string _, string _, GeminiUsageMetadata? badUsage) = GeminiStreamParser.ParseCandidatesAndUsage("{\"usageMetadata\":{\"promptTokenCount\":\"bad\",\"thoughtsTokenCount\":9999999999999}}");
        Assert.NotNull(badUsage);
        Assert.Equal(0, badUsage.PromptTokenCount);
        Assert.Equal(0, badUsage.ThoughtsTokenCount);
        Assert.Equal((string.Empty, string.Empty, null), GeminiStreamParser.ParseCandidatesAndUsage((string?)null));
        Assert.Null(GeminiStreamParser.ExtractErrorMessage((string?)null));
        Assert.Equal(string.Empty, GeminiStreamParser.RedactSecrets(null));
        Assert.Null(GeminiStreamParser.ExtractCompletedDecisionTag(null));
    }

    private static byte[] MakeCandidateJson(
        string text,
        int promptTokens = 120,
        int candidateTokens = 45,
        int thoughtsTokens = 0,
        bool includeThought = false,
        bool includeUsage = true)
    {
        List<Dictionary<string, object>> parts = [];
        if (includeThought)
        {
            parts.Add(new Dictionary<string, object>
            {
                ["thought"] = true,
                ["text"] = "INTERNAL_THOUGHT_LEAK",
            });
        }

        parts.Add(new Dictionary<string, object>
        {
            ["text"] = text,
        });

        Dictionary<string, object> payload = new()
        {
            ["candidates"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["content"] = new Dictionary<string, object>
                    {
                        ["parts"] = parts,
                    },
                },
            },
        };

        if (includeUsage)
        {
            payload["usageMetadata"] = new Dictionary<string, object>
            {
                ["promptTokenCount"] = promptTokens,
                ["candidatesTokenCount"] = candidateTokens,
                ["thoughtsTokenCount"] = thoughtsTokens,
                ["totalTokenCount"] = promptTokens + candidateTokens + thoughtsTokens,
            };
        }

        return JsonSerializer.SerializeToUtf8Bytes(payload);
    }
}
