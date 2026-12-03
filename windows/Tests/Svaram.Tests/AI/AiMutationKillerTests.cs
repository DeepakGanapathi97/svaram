using System.Net;
using System.Net.Sockets;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Kills remaining non-trivial mutants across Svaram.AI boundaries, parsers, retry, hedging, and Gemini pipeline.</summary>
public sealed class AiMutationKillerTests
{
    private static readonly ActiveAppContext IdeContext = new("Antigravity", "antigravity.exe", "Code / IDE");

    /// <summary>Verifies HttpClientFactory creates SocketsHttpHandler with HTTP/2 multiplexing, decompression, and null guards.</summary>
    [Fact]
    public void HttpClientFactoryConfiguresHandlerAndValidatesNullHandler()
    {
        using SocketsHttpHandler sockets = HttpClientFactory.CreateDefaultSocketsHandler();
        Assert.True(sockets.EnableMultipleHttp2Connections);
        Assert.Equal(DecompressionMethods.GZip | DecompressionMethods.Deflate, sockets.AutomaticDecompression);
        Assert.Equal(TimeSpan.FromMinutes(2), sockets.PooledConnectionLifetime);

        Assert.Throws<ArgumentNullException>(() => HttpClientFactory.CreateClient(null!, disposeHandler: true));
        using HttpClient client = HttpClientFactory.CreateClient(sockets, disposeHandler: false);
        Assert.Equal(Timeout.InfiniteTimeSpan, client.Timeout);
    }

    /// <summary>Verifies RetryPolicy status boundaries and offline vs transient socket errors.</summary>
    [Fact]
    public void RetryPolicyEnforcesStatusBoundariesAndOfflineSocketExclusion()
    {
        Assert.False(RetryPolicy.IsTransient(499));
        Assert.True(RetryPolicy.IsTransient(500));
        Assert.True(RetryPolicy.IsTransient(599));
        Assert.False(RetryPolicy.IsTransient(600));

        HttpRequestException netDown = new(
            HttpRequestError.ConnectionError,
            "down",
            new SocketException((int)SocketError.NetworkDown));
        HttpRequestException netUnreachable = new(
            HttpRequestError.ConnectionError,
            "unreachable",
            new SocketException((int)SocketError.NetworkUnreachable));
        HttpRequestException connReset = new(
            HttpRequestError.ConnectionError,
            "reset",
            new SocketException((int)SocketError.ConnectionReset));

        Assert.False(RetryPolicy.IsTransient(netDown));
        Assert.False(RetryPolicy.IsTransient(netUnreachable));
        Assert.True(RetryPolicy.IsTransient(connReset));

        IOException ioNetDown = new("io", new SocketException((int)SocketError.NetworkDown));
        IOException ioNetUnreach = new("io", new SocketException((int)SocketError.NetworkUnreachable));
        IOException ioConnAborted = new("io", new SocketException((int)SocketError.ConnectionAborted));
        Assert.False(RetryPolicy.IsTransient(ioNetDown));
        Assert.False(RetryPolicy.IsTransient(ioNetUnreach));
        Assert.True(RetryPolicy.IsTransient(ioConnAborted));
        Assert.False(RetryPolicy.IsTransient(new InvalidOperationException("non-transient")));
    }

    /// <summary>Verifies GeminiRequestBuilder supported MIME types, case normalization, and minimum byte boundaries.</summary>
    [Theory]
    [InlineData("audio/wav", 1025)]
    [InlineData("audio/aac", 65)]
    [InlineData("audio/mp4", 65)]
    [InlineData("audio/m4a", 65)]
    [InlineData("audio/ogg", 65)]
    [InlineData("audio/webm", 65)]
    [InlineData("audio/mpeg", 65)]
    [InlineData("audio/flac", 65)]
    public void GeminiRequestBuilderAcceptsSupportedMimeTypesAtExactMinimumLength(string mimeType, int minBytes)
    {
        byte[] audio = new byte[minBytes];
        GeminiGenerateContentRequest request = GeminiRequestBuilder.BuildDictationRequest(
            audio,
            mimeType: $"  {mimeType.ToUpperInvariant()}  ",
            audioDurationSeconds: 1.0,
            mode: OutputMode.Direct);
        GeminiInlineAudioData? inlineData = request.Contents[0].Parts[0].InlineData;
        Assert.NotNull(inlineData);
        Assert.Equal(mimeType, inlineData.MimeType);
        Assert.Equal(Convert.ToBase64String(audio), inlineData.Data);
    }

    /// <summary>Verifies GeminiRequestBuilder and GeminiServiceException validation guards and classification boundaries.</summary>
    [Fact]
    public void GeminiContractsAndExceptionsEnforceGuardsAndBoundaries()
    {
        Assert.Equal("audio/wav", GeminiRequestBuilder.NormalizeAudioMimeType(null));
        Assert.Equal("audio/wav", GeminiRequestBuilder.NormalizeAudioMimeType("   "));
        Assert.Equal("audio/mp4", GeminiRequestBuilder.NormalizeAudioMimeType("  AUDIO/MP4  "));
        Assert.True(GeminiRequestBuilder.IsSupportedAudioMimeType("audio/mp4"));

        ArgumentException badMime = Assert.Throws<ArgumentException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(new byte[128], mimeType: "video/mp4"));
        Assert.Contains("Unsupported audio MIME type", badMime.Message, StringComparison.Ordinal);

        GeminiServiceException wavTooShort = Assert.Throws<GeminiServiceException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(new byte[1024], mimeType: "audio/wav"));
        Assert.Equal(GeminiErrorKind.EmptyAudio, wavTooShort.Kind);

        GeminiServiceException oggTooShort = Assert.Throws<GeminiServiceException>(() =>
            GeminiRequestBuilder.BuildDictationRequest(new byte[64], mimeType: "audio/ogg"));
        Assert.Equal(GeminiErrorKind.EmptyAudio, oggTooShort.Kind);

        GeminiGenerateContentRequest smartReq = GeminiRequestBuilder.BuildSmartTransformRequest("hello", dictionaryTerms: null);
        Assert.Contains("hello", smartReq.Contents[0].Parts[0].Text, StringComparison.Ordinal);

        GeminiGenerateContentRequest dictateZeroDuration = GeminiRequestBuilder.BuildDictationRequest(
            new byte[65],
            mimeType: "audio/ogg",
            audioDurationSeconds: 0.0,
            dictionaryTerms: ["a", "b"],
            customSystemInstruction: null!);
        Assert.NotNull(dictateZeroDuration.SystemInstruction);

        ActiveAppContext secureCtx = new("1Password", "1password.exe", "General", "Vault", "Secrets", "pw", "around", isSecureField: true);
        GeminiGenerateContentRequest secureReq = GeminiRequestBuilder.BuildDictationRequest(
            new byte[65],
            mimeType: "audio/ogg",
            mode: OutputMode.SmartContextual,
            appContext: secureCtx,
            includeCursorContext: true);
        string secureSys = secureReq.SystemInstruction!.Parts[0].Text;
        Assert.DoesNotContain("pw", secureSys, StringComparison.Ordinal);
        Assert.DoesNotContain("around", secureSys, StringComparison.Ordinal);

        GeminiServiceException missingKey = GeminiServiceException.MissingApiKey();
        Assert.Equal(GeminiErrorKind.MissingApiKey, missingKey.Kind);
        Assert.Equal("Add a Gemini API key in Preferences", missingKey.ConsumerMessage);

        GeminiServiceException timeoutEx = GeminiServiceException.Timeout("timed out");
        Assert.Equal(GeminiErrorKind.Timeout, timeoutEx.Kind);
        Assert.Equal("DEADLINE_EXCEEDED", timeoutEx.ErrorStatus);

        GeminiServiceException netEx = GeminiServiceException.NetworkError("drop");
        Assert.Equal(GeminiErrorKind.NetworkError, netEx.Kind);
        Assert.Equal("Service error (0): drop", netEx.ConsumerMessage);
    }

    /// <summary>Verifies ExchangeRateService zero-timeout fallback and IOException fallback to ECB.</summary>
    [Fact(Timeout = 5000)]
    public async Task ExchangeRateServiceHandlesZeroTimeoutFallbackAndIoException()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource reqEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler handler = new(time, (idx, _) =>
        {
            if (idx == 1)
            {
                return ScriptedHttpResponse.FromException(new IOException("pipe broken"));
            }

            return new ScriptedHttpResponse
            {
                HangForever = true,
                OnRequestReceived = _ => reqEntered.TrySetResult(),
            };
        });

        using ExchangeRateService service = new(handler, time, timeout: TimeSpan.Zero);
        Task<ExchangeRateResult?> task = service.FetchUsdToInrRateAsync(ct);

        await reqEntered.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(15), ct);
        time.Advance(TimeSpan.FromSeconds(15));

        Assert.Null(await task);
        Assert.Equal(2, handler.RequestCount);
    }

    /// <summary>Verifies GeminiClient log events, 200/299/199/300 status bounds, non-SSE JSON, RetryAfter, and timeouts.</summary>
    [Fact(Timeout = 5000)]
    public async Task GeminiClientEmitsLogsAndHandlesStatusBoundsHeadersAndTimeouts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        time.SetUtcNow(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        List<GeminiLogEvent> logs = [];
        int scenario = 0;

        using FakeHttpMessageHandler primary = new(time, (_, _) =>
        {
            time.Advance(TimeSpan.FromMilliseconds(25));
            return scenario switch
            {
                0 => new ScriptedHttpResponse
                {
                    StatusCode = HttpStatusCode.OK,
                },
                1 => ScriptedHttpResponse.Json((HttpStatusCode)299, """{"models":[]}"""),
                2 => ScriptedHttpResponse.Json((HttpStatusCode)199, """{"status":"EARLY_REJECT"}"""),
                3 => ScriptedHttpResponse.Json((HttpStatusCode)300, """{"error":{"message":"redirected"}}"""),
                4 => ScriptedHttpResponse.Json(
                    (HttpStatusCode)299,
                    """{"candidates":[{"content":{"parts":[{"text":"plain 299 ok"}]}}],"usageMetadata":{"promptTokenCount":10,"candidatesTokenCount":5,"totalTokenCount":15}}"""),
                5 => ScriptedHttpResponse.FromException(new OperationCanceledException("socket timed out", new SocketException((int)SocketError.TimedOut))),
                _ => ScriptedHttpResponse.Json(
                    HttpStatusCode.TooManyRequests,
                    """{"error":{"code":429,"message":"slow down","status":"RESOURCE_EXHAUSTED"}}""",
                    extraHeaders: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Retry-After"] = time.GetUtcNow().AddSeconds(-10).ToString("R"),
                    }),
            };
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            hedgePolicy: HedgePolicy.Disabled,
            timeProvider: time,
            logSink: logs.Add);

        Assert.Throws<ArgumentNullException>(() => new GeminiClient(primaryHandler: null!, hedgePolicy: HedgePolicy.Disabled));

        // 1. Prewarm emits log with status and >= 0 duration.
        await client.PrewarmConnectionAsync("AIzaMutationKey", ct);
        Assert.Contains(logs, l => l.EventName == "gemini_prewarm" && l.HttpStatusCode == 200 && l.DurationMs >= 25);

        // 2. VerifyApiKey timeout validation & empty models list + 199/300 status error.
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.VerifyApiKeyAsync("AIzaMutationKey", TimeSpan.Zero, ct));

        scenario = 1;
        IReadOnlyList<string> emptyModels = await client.VerifyApiKeyAsync("AIzaMutationKey", ct);
        Assert.Empty(emptyModels);
        Assert.Contains(logs, l => l.EventName == "gemini_verify" && l.HttpStatusCode == 299);

        scenario = 2;
        GeminiServiceException ex199 = await Assert.ThrowsAsync<GeminiServiceException>(() => client.VerifyApiKeyAsync("AIzaMutationKey", ct));
        Assert.Equal(199, ex199.HttpStatusCode);
        Assert.Equal("EARLY_REJECT", ex199.ErrorStatus);

        scenario = 3;
        GeminiServiceException ex300 = await Assert.ThrowsAsync<GeminiServiceException>(() => client.VerifyApiKeyAsync("AIzaMutationKey", ct));
        Assert.Equal(300, ex300.HttpStatusCode);

        // 3. ProcessAudioAsync with status 299, non-SSE JSON body, empty appContext, and skipPolishing=true.
        scenario = 4;
        List<string> statuses = [];
        GeminiDictationResult res299 = await client.ProcessAudioAsync(
            new byte[1200],
            audioDurationSeconds: 1.5,
            mimeType: "audio/wav",
            apiKey: "AIzaMutationKey",
            mode: OutputMode.Polish,
            skipPolishing: true,
            customSystemInstruction: null!,
            appContext: null,
            includeCursorContext: false,
            onStatusUpdate: statuses.Add,
            cancellationToken: ct);
        Assert.Equal("plain 299 ok", res299.StructuredOutput);
        Assert.Contains("Transcribing speech", statuses);
        Assert.Contains(logs, l => l.EventName == "gemini_success" && l.HttpStatusCode == 299 && l.PromptTokens == 10);

        // Empty app name in SmartContextual reports "Formatting for Active App".
        statuses.Clear();
        _ = await client.ProcessAudioAsync(
            new byte[1200],
            audioDurationSeconds: 1.5,
            mimeType: "audio/wav",
            apiKey: "AIzaMutationKey",
            mode: OutputMode.SmartContextual,
            appContext: new ActiveAppContext(string.Empty),
            onStatusUpdate: statuses.Add,
            cancellationToken: ct);
        Assert.Contains("Formatting for Active App", statuses);

        // 4. OperationCanceledException wrapping SocketException(TimedOut) maps to 408 Timeout and retries.
        scenario = 5;
        Task<string> timeoutTask = client.TransformTextAsync("hello", OutputMode.Polish, apiKey: "AIzaMutationKey", cancellationToken: ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(PipelineDefaults.TransientRetryDelaySeconds), ct);
        time.Advance(TimeSpan.FromSeconds(PipelineDefaults.TransientRetryDelaySeconds));
        GeminiServiceException timeoutEx = await Assert.ThrowsAsync<GeminiServiceException>(() => timeoutTask);
        Assert.Equal(GeminiErrorKind.Timeout, timeoutEx.Kind);
        Assert.Contains(logs, l => l.EventName == "gemini_error" && l.HttpStatusCode == 408);

        // 5. Past Retry-After date header clamps to TimeSpan.Zero.
        scenario = 6;
        Task<string> rateLimitTask = client.TransformTextAsync("hello", OutputMode.Polish, apiKey: "AIzaMutationKey", cancellationToken: ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(RetryPolicy.RateLimitRetryDelaySeconds), ct);
        time.Advance(TimeSpan.FromSeconds(RetryPolicy.RateLimitRetryDelaySeconds));
        GeminiServiceException rateLimitEx = await Assert.ThrowsAsync<GeminiServiceException>(() => rateLimitTask);
        Assert.Equal(TimeSpan.Zero, rateLimitEx.RetryAfter);
        Assert.Equal(GeminiErrorKind.QuotaExceeded, rateLimitEx.Kind);

        // 6. Disposed client throws ObjectDisposedException and Prewarm no-ops cleanly.
        client.Dispose();
        client.Dispose();
        await client.PrewarmConnectionAsync("AIzaMutationKey", ct);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.VerifyApiKeyAsync("AIzaMutationKey", ct));
    }

    /// <summary>Verifies GeminiClient 120s total resource timeout fires during retry backoff and retry attempt.</summary>
    [Fact(Timeout = 5000)]
    public async Task GeminiClient120SecondResourceTimeoutTriggersDuringRetryAndAttempt()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource attemptEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int callCount = 0;

        using FakeHttpMessageHandler handler = new(time, (_, _) =>
        {
            callCount++;
            if (callCount == 1)
            {
                return ScriptedHttpResponse.Json(HttpStatusCode.ServiceUnavailable, """{"error":{"code":503,"message":"busy"}}""");
            }

            return new ScriptedHttpResponse
            {
                HangForever = true,
                OnRequestReceived = _ => attemptEntered.TrySetResult(),
            };
        });

        using GeminiClient client = new(
            primaryHandler: handler,
            hedgePolicy: HedgePolicy.Disabled,
            timeProvider: time);

        Task<string> task = client.TransformTextAsync("hello", OutputMode.Polish, apiKey: "AIzaMutationKey", cancellationToken: ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(PipelineDefaults.TransientRetryDelaySeconds), ct);
        time.Advance(TimeSpan.FromSeconds(PipelineDefaults.TransientRetryDelaySeconds));
        await attemptEntered.Task.WaitAsync(ct);

        await time.WaitForTimerAsync(TimeSpan.FromSeconds(90), ct);
        time.Advance(TimeSpan.FromSeconds(90));
        GeminiServiceException ex = await Assert.ThrowsAsync<GeminiServiceException>(() => task);
        Assert.Equal(GeminiErrorKind.Timeout, ex.Kind);
    }

    /// <summary>Verifies HedgeCoordinator argument guards, decode grace delay when primary has first token, and stall callback.</summary>
    [Fact(Timeout = 5000)]
    public async Task HedgeCoordinatorHandlesGuardsGraceWindowAndStallCallback()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        HedgePolicy policy = new(firstTokenDelaySeconds: 2.0, completionGraceSeconds: 3.0, outputTokensPerSecond: 10.0, stallDeadlineSeconds: 10.0);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            HedgeCoordinator.ExecuteAsync<string>(null!, (_, _) => Task.FromResult("b"), policy, 10, 0, time, null, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            HedgeCoordinator.ExecuteAsync<string>((_, _) => Task.FromResult("a"), null!, policy, 10, 0, time, null, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            HedgeCoordinator.ExecuteAsync<string>((_, _) => Task.FromResult("a"), (_, _) => Task.FromResult("b"), null!, 10, 0, time, null, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            HedgeCoordinator.ExecuteAsync<string>((_, _) => Task.FromResult("a"), (_, _) => Task.FromResult("b"), policy, 10, 0, null!, null, ct));

        // Primary produces first token; expectedDecode = 50/10 = 5.0s; remaining = 5.0 + 3.0 - 2.0 = 6.0s.
        TaskCompletionSource<string> primaryTcs = new();
        int backupCount = 0;
        Task<HedgeCoordinator.HedgeWinner<string>> hedgedTask = HedgeCoordinator.ExecuteAsync<string>(
            (progress, token) =>
            {
                progress.MarkFirstToken();
                return primaryTcs.Task.WaitAsync(token);
            },
            (_, _) =>
            {
                Interlocked.Increment(ref backupCount);
                return Task.FromResult("backup");
            },
            policy,
            expectedOutputTokens: 50,
            uploadBytes: 0,
            timeProvider: time,
            onStallCanceled: null,
            operationToken: ct);

        await time.WaitForTimerAsync(TimeSpan.FromSeconds(2.0), ct);
        time.Advance(TimeSpan.FromSeconds(2.0));
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(6.0), ct);
        Assert.Equal(0, backupCount);

        time.Advance(TimeSpan.FromSeconds(6.0));
        HedgeCoordinator.HedgeWinner<string> winner = await hedgedTask;
        Assert.Equal("backup", winner.Response);
        Assert.True(winner.FromBackup);
        Assert.True(winner.PrimaryHadFirstToken);
        Assert.Equal(1, backupCount);

        // Stall deadline triggers onStallCanceled callback.
        bool stalled = false;
        Task<HedgeCoordinator.HedgeWinner<string>> stallTask = HedgeCoordinator.ExecuteAsync<string>(
            (_, token) => new TaskCompletionSource<string>().Task.WaitAsync(token),
            (_, token) => new TaskCompletionSource<string>().Task.WaitAsync(token),
            policy,
            expectedOutputTokens: 10,
            uploadBytes: 0,
            timeProvider: time,
            onStallCanceled: () => stalled = true,
            operationToken: ct);

        await time.WaitForTimerAsync(TimeSpan.FromSeconds(10.0), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(2.0), ct);
        time.Advance(TimeSpan.FromSeconds(2.0));
        time.Advance(TimeSpan.FromSeconds(8.0));

        await Assert.ThrowsAsync<GeminiServiceException>(() => stallTask);
        Assert.True(stalled);
    }

    /// <summary>Verifies OutputFraming, ResponseParser, GeminiStreamParser, and MarkdownSanitizer uncovered edges.</summary>
    [Fact]
    public void ParsersFramingAndSanitizersHandleEdgeBoundaries()
    {
        // OutputFraming: spoken signoff, spoken subject, single-line subject, spoken greeting, Chat Message lowercase vs proper noun.
        Assert.Equal("Body\n\nBest regards,", OutputFraming.StripUnspokenSignOff("Body\n\nBest regards,", "say best regards"));
        Assert.Equal("Body", OutputFraming.StripUnspokenSignOff("Body\n\nWarm regards,", "just say body"));
        Assert.Equal("Body", OutputFraming.StripUnspokenSignOff("Body\n\n[Your Name]\n\n", "say body"));
        Assert.Equal("Subject: Update\n\nBody", OutputFraming.StripUnspokenSubject("Subject: Update\n\nBody", "include subject"));
        Assert.Equal("Subject: OnlyOneLine", OutputFraming.StripUnspokenSubject("Subject: OnlyOneLine", "body"));
        Assert.Equal("Body", OutputFraming.StripUnspokenSubject("Subject: Drop\n\nBody", "tell them body"));
        Assert.Equal("Hi Priya,\nBody", OutputFraming.StripUnspokenBareGreeting("Hi Priya,\nBody", "say hi Priya"));
        Assert.Equal("Body", OutputFraming.StripUnspokenBareGreeting("Hi there,\n\nBody", "send body"));
        Assert.Equal("Hey Priya, can you check?", OutputFraming.JoinChatGreeting("Hey Priya,\n\nCan you check?", "Chat Message"));
        Assert.Equal("Hey Priya,\nSvaram works", OutputFraming.JoinChatGreeting("Hey Priya,\nSvaram works", "Chat Message"));
        Assert.Equal("Hey Priya,\n\nCan you check?", OutputFraming.JoinChatGreeting("Hey Priya,\n\nCan you check?", "Executive Email"));

        // ResponseParser: escaped key prefix, \u0066/\u004F hex boundaries, template placeholders, Direct Transcript tag, stars in original_transcript.
        string escapedKeyJson = "{\"original_transcript\":\"said \\\"formatted_text\\\": \\\"fake\\\"\",\"decision\":\"Direct Transcript\",\"formatted_text\":\"real \\u004f\\u004F\\u0061\\u0066\"";
        SinglePassResult recovered = ResponseParser.ParseResponse(escapedKeyJson, appName: "Slack");
        Assert.Equal("said \"formatted_text\": \"fake\"", recovered.OriginalTranscript);
        Assert.Equal("real OOa\u0066", recovered.StructuredOutput);
        Assert.Equal("Slack • Direct Transcript", recovered.DisplayStatus);

        string recoveredOrigOnly = ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"*keep*\",\"formatted_text\":\"\"}");
        Assert.Equal("*keep*", recoveredOrigOnly);

        string truncatedOrigOnly = ResponseParser.StripJSONArtifactsIfNeeded("{\"original_transcript\":\"*partial*\",\"formatted_text\":");
        Assert.Equal("*partial*", truncatedOrigOnly);

        string templateLines = "Line 1: [ORIGINAL: ignored]\nLine 2: [DECISION: ignored]\nLine 3: [STRUCTURED OUTPUT]\nLine 3+: [VERBATIM]\nActual body";
        SinglePassResult legacy = ResponseParser.ParseResponse(templateLines, fallbackMode: OutputMode.Polish);
        Assert.Equal("Actual body", legacy.StructuredOutput);

        // GeminiStreamParser: totalTokenCount fallback and malformed error objects.
        (string _, string _, GeminiUsageMetadata? usage) = GeminiStreamParser.ParseCandidatesAndUsage(
            """{"candidates":[],"usageMetadata":{"promptTokenCount":12,"candidatesTokenCount":5,"thoughtsTokenCount":3}}""");
        Assert.NotNull(usage);
        Assert.Equal(20, usage.TotalTokenCount);
        Assert.Null(GeminiStreamParser.ExtractErrorMessage("""{"error":"string-not-object"}"""u8));
        Assert.Null(GeminiStreamParser.ExtractErrorMessage("""{"error":{"message":123}}"""u8));

        // MarkdownSanitizer: negation prefixes, explicit forbid cues, block comment, CRLF inline code, nested stars.
        Assert.False(MarkdownSanitizer.ShouldAllowMarkdownStars(
            spokenOrSourceText: "please don't format it in markdown"));
        Assert.False(MarkdownSanitizer.ShouldAllowMarkdownStars(
            customInstruction: "Use **Header:** but never emit markdown",
            isCustomInstructionExplicit: true));
        Assert.True(MarkdownSanitizer.ShouldAllowMarkdownStars(
            customInstruction: "Always render **Summary:** bold headers",
            isCustomInstructionExplicit: true));
        Assert.Equal("/*\n* bullet\n*/\r\n`a*b` and bold", MarkdownSanitizer.StripUnauthorizedMarkdownStars("/*\n* bullet\n*/\r\n`a*b` and **bold**"));
        Assert.Equal("nested italic", MarkdownSanitizer.StripUnauthorizedMarkdownStars("**nested *italic***"));
        Assert.Equal("triple text", MarkdownSanitizer.StripUnauthorizedMarkdownStars("***triple text***"));
    }
}
