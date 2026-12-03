using System.Net;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.Live;

/// <summary>Live smoke tests calling Google Gemini directly when <c>SVARAM_LIVE=1</c> and <c>GEMINI_API_KEY</c> are set.</summary>
public sealed class GeminiLiveSmokeTests
{
    private const string LiveEnvVar = "SVARAM_LIVE";
    private const string ApiKeyEnvVar = "GEMINI_API_KEY";

    /// <summary>Runs one dictate, one transform, and one smart transform directly against Gemini and verifies HTTP 2xx without key leaks.</summary>
    [Fact(Timeout = 60_000)]
    public async Task LiveDirectGeminiEndpointsRespondWithSuccessForDictateTransformAndSmartTransform()
    {
        Assert.SkipUnless(
            IsLiveEnabled(),
            "Live smoke test skipped unless SVARAM_LIVE=1 is set.");

        string? apiKey = Environment.GetEnvironmentVariable(ApiKeyEnvVar)?.Trim();
        Assert.False(
            string.IsNullOrWhiteSpace(apiKey),
            "GEMINI_API_KEY must be set when SVARAM_LIVE=1.");

        CancellationToken ct = TestContext.Current.CancellationToken;
        using WireRecordingHandler recordingHandler = new(HttpClientFactory.CreateDefaultSocketsHandler());
        using SocketsHttpHandler backupHandler = HttpClientFactory.CreateDefaultSocketsHandler();
        using GeminiClient client = new(
            primaryHandler: recordingHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: HttpClientFactory.CreateDefaultSocketsHandler,
            hedgePolicy: HedgePolicy.Disabled);

        IReadOnlyList<string> models = await client.VerifyApiKeyAsync(apiKey, ct);
        Assert.NotEmpty(models);

        // 1. Dictate with a 2-second speech-free WAV payload.
        byte[] silentWav = WavCodec.BuildWav(new short[AudioDefaults.TargetSampleRateHz * 2]);
        GeminiDictationResult dictateResult = await client.ProcessAudioAsync(
            audioData: silentWav,
            audioDurationSeconds: 2.0,
            mimeType: "audio/wav",
            apiKey: apiKey,
            mode: OutputMode.SmartContextual,
            cancellationToken: ct);
        Assert.NotNull(dictateResult);
        Assert.True(
            string.IsNullOrWhiteSpace(dictateResult.StructuredOutput) || dictateResult.StructuredOutput.Length <= 1000,
            $"Expected empty/no-speech or short transcript for 2s silent WAV, got actionTag='{dictateResult.ActionTag}', origLen={dictateResult.OriginalTranscript.Length}, outLen={dictateResult.StructuredOutput.Length}.");

        // 2. Transform with short text.
        string transformed = await client.TransformTextAsync(
            sourceText: "pls review the api docs when u get a chance",
            targetMode: OutputMode.Formal,
            apiKey: apiKey,
            cancellationToken: ct);
        Assert.False(string.IsNullOrWhiteSpace(transformed));

        // 3. Smart transform with short text.
        GeminiSmartTransformResult smartResult = await client.SmartTransformTextAsync(
            sourceText: "hey team let us move standup to 10am tomorrow",
            apiKey: apiKey,
            cancellationToken: ct);
        Assert.False(string.IsNullOrWhiteSpace(smartResult.TransformedText));

        IReadOnlyList<RecordedWireRequest> wireRequests = recordingHandler.Requests;
        Assert.Equal(4, wireRequests.Count);
        Assert.All(wireRequests, r =>
        {
            Assert.InRange((int)r.StatusCode, 200, 299);
            Assert.Equal("generativelanguage.googleapis.com", r.Host);
            Assert.False(r.UrlContainsKey);
        });
    }

    /// <summary>Encodes a clip with OpusOggEncoder and verifies direct Gemini accepts Ogg Opus with HTTP 2xx.</summary>
    [Fact(Timeout = 60_000)]
    public async Task LiveDirectGeminiAcceptsOpusOggEncodedClipAndReturnsSuccess()
    {
        Assert.SkipUnless(
            IsLiveEnabled(),
            "Live smoke test skipped unless SVARAM_LIVE=1 is set.");

        string? apiKey = Environment.GetEnvironmentVariable(ApiKeyEnvVar)?.Trim();
        Assert.False(
            string.IsNullOrWhiteSpace(apiKey),
            "GEMINI_API_KEY must be set when SVARAM_LIVE=1.");

        CancellationToken ct = TestContext.Current.CancellationToken;
        using WireRecordingHandler recordingHandler = new(HttpClientFactory.CreateDefaultSocketsHandler());
        using SocketsHttpHandler backupHandler = HttpClientFactory.CreateDefaultSocketsHandler();
        using GeminiClient client = new(
            primaryHandler: recordingHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: HttpClientFactory.CreateDefaultSocketsHandler,
            hedgePolicy: HedgePolicy.Disabled);

        short[] samples = new short[AudioDefaults.OpusSampleRateHz * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            double t = i / (double)AudioDefaults.OpusSampleRateHz;
            samples[i] = (short)(2000.0 * Math.Sin(2.0 * Math.PI * 330.0 * t));
        }

        byte[] wav = WavCodec.BuildWav(samples);
        OpusOggEncoder encoder = new();
        EncodedAudio? encoded = encoder.Encode(wav);
        Assert.NotNull(encoded);
        Assert.Equal(AudioDefaults.OpusOggMimeType, encoded.MimeType);

        GeminiDictationResult result = await client.ProcessAudioAsync(
            audioData: encoded.Bytes,
            audioDurationSeconds: 2.0,
            mimeType: encoded.MimeType,
            apiKey: apiKey,
            mode: OutputMode.Direct,
            skipPolishing: true,
            cancellationToken: ct);

        Assert.NotNull(result);
        RecordedWireRequest wire = Assert.Single(recordingHandler.Requests);
        Assert.InRange((int)wire.StatusCode, 200, 299);
        Assert.Equal("generativelanguage.googleapis.com", wire.Host);
        Assert.False(wire.UrlContainsKey);
    }

    private static bool IsLiveEnabled() =>
        string.Equals(
            Environment.GetEnvironmentVariable(LiveEnvVar)?.Trim(),
            "1",
            StringComparison.Ordinal);

    private sealed record RecordedWireRequest(HttpStatusCode StatusCode, string? Host, bool UrlContainsKey);

    private sealed class WireRecordingHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        private readonly Lock _sync = new();
        private readonly List<RecordedWireRequest> _requests = [];

        public IReadOnlyList<RecordedWireRequest> Requests
        {
            get
            {
                lock (_sync)
                {
                    return [.. _requests];
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            string url = request.RequestUri?.AbsoluteUri ?? string.Empty;
            bool urlContainsKey = url.Contains("key=", StringComparison.OrdinalIgnoreCase);

            lock (_sync)
            {
                _requests.Add(new RecordedWireRequest(response.StatusCode, request.RequestUri?.Host, urlContainsKey));
            }

            return response;
        }
    }
}
