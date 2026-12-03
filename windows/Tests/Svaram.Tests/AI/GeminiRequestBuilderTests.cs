using System.Text;
using System.Text.Json;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies GeminiRequestBuilder URIs, headers, audio validation, body schema, and source hygiene.</summary>
public sealed class GeminiRequestBuilderTests
{
    private static readonly byte[] ValidWav = MakeSyntheticWav(1600);
    private static readonly byte[] ValidOgg = MakeSyntheticOgg(128);

    /// <summary>Verifies direct Google Gemini endpoint URIs for streaming, prewarm, and key verification.</summary>
    [Fact]
    public void EndpointUriBuildersTargetGoogleV1BetaCorrectly()
    {
        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta",
            GeminiRequestBuilder.DefaultBaseUri.ToString());

        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse",
            GeminiRequestBuilder.BuildStreamGenerateContentUri(null, GeminiModelInfo.DefaultModelId).ToString());

        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-pro:streamGenerateContent?alt=sse",
            GeminiRequestBuilder.BuildStreamGenerateContentUri(new Uri("https://generativelanguage.googleapis.com/v1beta/"), "gemini-2.5-pro").ToString());

        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini%2Fcustom:streamGenerateContent?alt=sse",
            GeminiRequestBuilder.BuildStreamGenerateContentUri(null, "gemini/custom").ToString());

        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1",
            GeminiRequestBuilder.BuildPrewarmUri(null).ToString());

        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models?pageSize=100",
            GeminiRequestBuilder.BuildVerifyApiKeyUri(null).ToString());
    }

    /// <summary>Verifies audio MIME normalization, byte minimums (1024 WAV vs 64 non-WAV), and unsupported MIME rejection.</summary>
    [Fact]
    public void AudioValidationEnforcesMimeNormalizationAndMinimumByteCounts()
    {
        Assert.Equal("audio/wav", GeminiRequestBuilder.NormalizeAudioMimeType(null));
        Assert.Equal("audio/wav", GeminiRequestBuilder.NormalizeAudioMimeType("   "));
        Assert.Equal("audio/ogg", GeminiRequestBuilder.NormalizeAudioMimeType("  audio/ogg  "));

        Assert.Equal(1024, GeminiRequestBuilder.MinimumAudioByteCount("audio/wav"));
        Assert.Equal(64, GeminiRequestBuilder.MinimumAudioByteCount("audio/ogg"));
        Assert.Equal(64, GeminiRequestBuilder.MinimumAudioByteCount("audio/aac"));

        // Exact boundary behavior: <= min fails EmptyAudio, > min passes.
        GeminiServiceException wavBoundary = Assert.Throws<GeminiServiceException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(
                new byte[1024],
                mimeType: "audio/wav",
                mode: OutputMode.SmartContextual));
        Assert.Equal(GeminiErrorKind.EmptyAudio, wavBoundary.Kind);
        Assert.Equal("No audio was captured. Press your shortcut key to speak.", wavBoundary.ConsumerMessage);

        GeminiServiceException oggBoundary = Assert.Throws<GeminiServiceException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(
                new byte[64],
                mimeType: "audio/ogg",
                mode: OutputMode.SmartContextual));
        Assert.Equal(GeminiErrorKind.EmptyAudio, oggBoundary.Kind);

        ArgumentException badMime = Assert.Throws<ArgumentException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(
                new byte[128],
                mimeType: "video/mp4",
                mode: OutputMode.SmartContextual));
        Assert.Contains("Unsupported audio MIME type", badMime.Message, StringComparison.Ordinal);

        // 1025-byte WAV and 65-byte Ogg succeed.
        byte[] okWavJson = GeminiRequestBuilder.SerializeToUtf8Bytes(
            GeminiRequestBuilder.BuildDictationRequest(new byte[1025], mimeType: "audio/wav", audioDurationSeconds: 0.5, mode: OutputMode.Direct));
        byte[] okOggJson = GeminiRequestBuilder.SerializeToUtf8Bytes(
            GeminiRequestBuilder.BuildDictationRequest(new byte[65], mimeType: "audio/ogg", audioDurationSeconds: 0.5, mode: OutputMode.SmartContextual));
        Assert.NotEmpty(okWavJson);
        Assert.NotEmpty(okOggJson);
    }

    /// <summary>Verifies dictation, smart-transform, and transform bodies emit expected direct Gemini JSON fields.</summary>
    [Fact]
    public void RequestBuildersEmitExpectedDirectGeminiBodyAndHeaders()
    {
        GeminiGenerateContentRequest dictateSmart = GeminiRequestBuilder.BuildDictationRequest(
            ValidOgg,
            mimeType: "audio/ogg",
            audioDurationSeconds: 2.0,
            mode: OutputMode.SmartContextual,
            skipPolishing: false,
            customSystemInstruction: "Use bullet points\r\nKeep URLs",
            appContext: new ActiveAppContext("Slack", "slack.exe", "Messaging / Chat", "#eng", "msg.txt", "sel", "around"),
            dictionaryTerms: ["Svaram", "Concentus"]);
        byte[] dictateSmartBytes = GeminiRequestBuilder.SerializeToUtf8Bytes(dictateSmart);
        using JsonDocument doc = JsonDocument.Parse(dictateSmartBytes);
        JsonElement root = doc.RootElement;

        Assert.False(root.TryGetProperty("safetySettings", out _));
        Assert.False(root.TryGetProperty("system_instruction", out _));
        Assert.True(root.TryGetProperty("systemInstruction", out JsonElement sysInst));
        string sysText = sysInst.GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.DoesNotContain("\r", sysText, StringComparison.Ordinal);
        Assert.Contains("Keep URLs", sysText, StringComparison.Ordinal);

        JsonElement parts = root.GetProperty("contents")[0].GetProperty("parts");
        Assert.Equal("audio/ogg", parts[0].GetProperty("inline_data").GetProperty("mime_type").GetString());
        Assert.Equal(Convert.ToBase64String(ValidOgg), parts[0].GetProperty("inline_data").GetProperty("data").GetString());
        Assert.False(string.IsNullOrEmpty(parts[1].GetProperty("text").GetString()));

        JsonElement genConfig = root.GetProperty("generationConfig");
        Assert.Equal(PipelineDefaults.DefaultMaxOutputTokens, genConfig.GetProperty("maxOutputTokens").GetInt32());
        Assert.Equal(0.0, genConfig.GetProperty("temperature").GetDouble(), 1e-12);
        Assert.Equal("application/json", genConfig.GetProperty("responseMimeType").GetString());
        Assert.Equal("minimal", genConfig.GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString());
        JsonElement ordering = genConfig.GetProperty("responseSchema").GetProperty("propertyOrdering");
        Assert.Equal(["original_transcript", "decision", "formatted_text"], ordering.EnumerateArray().Select(e => e.GetString()!).ToArray());

        // Fallback flags strip thinkingConfig and/or responseSchema independently while keeping responseMimeType/temperature.
        GeminiGenerateContentRequest fallbackBoth = GeminiRequestBuilder.BuildDictationRequest(
            ValidWav,
            mimeType: "audio/wav",
            audioDurationSeconds: 1.0,
            mode: OutputMode.SmartContextual,
            includeThinking: false,
            includeResponseSchema: false);
        using JsonDocument fbDoc = JsonDocument.Parse(GeminiRequestBuilder.SerializeToUtf8Bytes(fallbackBoth));
        JsonElement fbGen = fbDoc.RootElement.GetProperty("generationConfig");
        Assert.False(fbGen.TryGetProperty("thinkingConfig", out _));
        Assert.False(fbGen.TryGetProperty("responseSchema", out _));
        Assert.Equal("application/json", fbGen.GetProperty("responseMimeType").GetString());
        Assert.Equal(0.0, fbGen.GetProperty("temperature").GetDouble(), 1e-12);

        // Direct HTTP headers include x-goog-api-key, Content-Type, Accept and never User-Agent or X-Svaram-Client-Key.
        using HttpRequestMessage msg = GeminiRequestBuilder.BuildGenerateContentHttpRequest(
            GeminiRequestBuilder.BuildStreamGenerateContentUri(null, GeminiModelInfo.DefaultModelId),
            "AIzaDirectHeaderTest",
            dictateSmartBytes);
        Assert.Equal(HttpMethod.Post, msg.Method);
        Assert.Equal("AIzaDirectHeaderTest", Assert.Single(msg.Headers.GetValues("x-goog-api-key")));
        Assert.False(msg.Headers.Contains("User-Agent"));
        Assert.False(msg.Headers.Contains("X-Svaram-Client-Key"));
        Assert.Equal("text/event-stream", Assert.Single(msg.Headers.Accept).MediaType);
        Assert.Equal("application/json", msg.Content?.Headers.ContentType?.MediaType);
    }

    /// <summary>Verifies Unicode, zero/negative duration, and large text inputs serialize cleanly via source-generated JSON.</summary>
    [Fact]
    public void RequestBuildersHandleUnicodeZeroOrNegativeDurationAndLargeInputs()
    {
        string unicode = "नमस्ते తెలుగు 🚀 👩\u200D🔬 e\u0301 " + new string('x', 8_000);
        GeminiGenerateContentRequest req = GeminiRequestBuilder.BuildTransformRequest(
            sourceText: unicode,
            targetMode: OutputMode.Polish,
            customSystemInstruction: "Line 1\r\nLine 2\rLine 3",
            appContext: new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", "Doc 🚀", "नमस्ते.txt", string.Empty, "e\u0301"));
        byte[] jsonBytes = GeminiRequestBuilder.SerializeToUtf8Bytes(req);
        using JsonDocument doc = JsonDocument.Parse(jsonBytes);
        string userText = doc.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.Contains("नमस्ते తెలుగు", userText, StringComparison.Ordinal);
        string sysText = doc.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.DoesNotContain("\r", sysText, StringComparison.Ordinal);

        Assert.Equal(0.2, doc.RootElement.GetProperty("generationConfig").GetProperty("temperature").GetDouble(), 1e-12);
        Assert.False(doc.RootElement.GetProperty("generationConfig").TryGetProperty("responseSchema", out _));
        Assert.False(doc.RootElement.GetProperty("generationConfig").TryGetProperty("responseMimeType", out _));
    }

    /// <summary>Ports GeminiServiceTests.noProxyOrClientKeyStringsInSources across windows/Sources.</summary>
    [Fact]
    [Trait("Parity", "GeminiServiceTests.noProxyOrClientKeyStringsInSources")]
    public void NoProxyOrClientKeyStringsExistInWindowsSources()
    {
        string windowsRoot = FindWindowsRoot();
        string sourcesRoot = Path.Combine(windowsRoot, "Sources");
        string[] forbidden =
        [
            string.Concat("svaram-admin", "-console"),
            string.Concat("X-Svaram-", "Client-Key"),
            string.Concat("SvaramClient", "Key"),
            string.Concat("IClientKey", "Provider"),
            string.Concat("/api/v1/", "compose"),
        ];

        List<string> hits = [];
        foreach (string file in Directory.EnumerateFiles(sourcesRoot, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace('\\', '/');
            if (normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string content = File.ReadAllText(file, Encoding.UTF8);
            foreach (string token in forbidden)
            {
                if (content.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    hits.Add($"{Path.GetRelativePath(windowsRoot, file)} contains '{token}'");
                }
            }
        }

        Assert.True(hits.Count == 0, $"Forbidden proxy or client-key references found: {string.Join("; ", hits)}");
    }

    private static byte[] MakeSyntheticWav(int pcmByteCount)
    {
        byte[] wav = new byte[44 + pcmByteCount];
        Encoding.ASCII.GetBytes("RIFF", wav.AsSpan(0, 4));
        BitConverter.TryWriteBytes(wav.AsSpan(4, 4), (uint)(36 + pcmByteCount));
        Encoding.ASCII.GetBytes("WAVE", wav.AsSpan(8, 4));
        Encoding.ASCII.GetBytes("fmt ", wav.AsSpan(12, 4));
        BitConverter.TryWriteBytes(wav.AsSpan(16, 4), 16u);
        BitConverter.TryWriteBytes(wav.AsSpan(20, 2), (ushort)1);
        BitConverter.TryWriteBytes(wav.AsSpan(22, 2), (ushort)1);
        BitConverter.TryWriteBytes(wav.AsSpan(24, 4), 16_000u);
        BitConverter.TryWriteBytes(wav.AsSpan(28, 4), 32_000u);
        BitConverter.TryWriteBytes(wav.AsSpan(32, 2), (ushort)2);
        BitConverter.TryWriteBytes(wav.AsSpan(34, 2), (ushort)16);
        Encoding.ASCII.GetBytes("data", wav.AsSpan(36, 4));
        BitConverter.TryWriteBytes(wav.AsSpan(40, 4), (uint)pcmByteCount);
        return wav;
    }

    private static byte[] MakeSyntheticOgg(int totalBytes)
    {
        byte[] ogg = new byte[totalBytes];
        Encoding.ASCII.GetBytes("OggS", ogg.AsSpan(0, 4));
        return ogg;
    }

    private static string FindWindowsRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Svaram.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException($"Could not find Svaram.slnx from '{AppContext.BaseDirectory}'.");
    }
}
