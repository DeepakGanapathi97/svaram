using System.Net;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.Live;

/// <summary>Live smoke tests calling Svaram Cloud compose endpoints when <c>SVARAM_LIVE=1</c> is set.</summary>
public sealed class ComposeLiveSmokeTests
{
    private const string LiveEnvVar = "SVARAM_LIVE";

    /// <summary>Calls compose once each for dictate, transform, and smart_transform and verifies 2xx responses and prompt-version headers.</summary>
    [Fact(Timeout = 60_000)]
    public async Task LiveComposeEndpointsRespondWithSuccessAndPromptVersionHeader()
    {
        Assert.SkipUnless(
            IsLiveEnabled(),
            "Live smoke test skipped unless SVARAM_LIVE=1 is set.");

        string? clientKey = Environment.GetEnvironmentVariable(AssemblyClientKeyProvider.ClientKeyEnvironmentVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(clientKey),
            "SVARAM_CLIENT_KEY must be set when SVARAM_LIVE=1.");

        CancellationToken ct = TestContext.Current.CancellationToken;
        using HeaderRecordingHandler recordingHandler = new(HttpClientFactory.CreateDefaultSocketsHandler());
        using SocketsHttpHandler backupHandler = HttpClientFactory.CreateDefaultSocketsHandler();
        using ComposeClient client = new(
            primaryHandler: recordingHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: HttpClientFactory.CreateDefaultSocketsHandler,
            clientKeyProvider: new AssemblyClientKeyProvider(),
            hedgePolicy: HedgePolicy.Disabled);

        // 1. Dictate with a 2-second speech-free WAV payload.
        byte[] silentWav = WavCodec.BuildWav(new short[AudioDefaults.TargetSampleRateHz * 2]);
        ComposeDictationResult dictateResult = await client.ProcessAudioAsync(
            audioData: silentWav,
            audioDurationSeconds: 2.0,
            mimeType: "audio/wav",
            speechDurationSeconds: 0.0,
            mode: OutputMode.SmartContextual,
            cancellationToken: ct);
        Assert.NotNull(dictateResult);
        Assert.False(string.IsNullOrWhiteSpace(dictateResult.PromptVersion));
        Assert.True(
            string.IsNullOrWhiteSpace(dictateResult.StructuredOutput) || dictateResult.StructuredOutput.Length <= 1000,
            $"Expected empty/no-speech or short transcript for 2s silent WAV, got actionTag='{dictateResult.ActionTag}', origLen={dictateResult.OriginalTranscript.Length}, outLen={dictateResult.StructuredOutput.Length}.");

        // 2. Transform with short text.
        string transformed = await client.TransformTextAsync(
            sourceText: "pls review the api docs when u get a chance",
            targetMode: OutputMode.Formal,
            cancellationToken: ct);
        Assert.False(string.IsNullOrWhiteSpace(transformed));

        // 3. Smart transform with short text.
        ComposeSmartTransformResult smartResult = await client.SmartTransformTextAsync(
            sourceText: "hey team let us move standup to 10am tomorrow",
            cancellationToken: ct);
        Assert.False(string.IsNullOrWhiteSpace(smartResult.TransformedText));
        Assert.False(string.IsNullOrWhiteSpace(smartResult.PromptVersion));

        IReadOnlyList<RecordedWireResponse> wireResponses = recordingHandler.Responses;
        Assert.Equal(3, wireResponses.Count);
        Assert.All(wireResponses, static r =>
        {
            Assert.InRange((int)r.StatusCode, 200, 299);
            Assert.False(string.IsNullOrWhiteSpace(r.PromptVersion));
        });
    }

    /// <summary>Encodes a clip with OpusOggEncoder and verifies Svaram Cloud compose returns HTTP 2xx and a prompt-version header.</summary>
    [Fact(Timeout = 60_000)]
    public async Task LiveComposeAcceptsOpusOggEncodedClipAndReturnsSuccess()
    {
        Assert.SkipUnless(
            IsLiveEnabled(),
            "Live smoke test skipped unless SVARAM_LIVE=1 is set.");

        string? clientKey = Environment.GetEnvironmentVariable(AssemblyClientKeyProvider.ClientKeyEnvironmentVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(clientKey),
            "SVARAM_CLIENT_KEY must be set when SVARAM_LIVE=1.");

        CancellationToken ct = TestContext.Current.CancellationToken;
        using HeaderRecordingHandler recordingHandler = new(HttpClientFactory.CreateDefaultSocketsHandler());
        using SocketsHttpHandler backupHandler = HttpClientFactory.CreateDefaultSocketsHandler();
        using ComposeClient client = new(
            primaryHandler: recordingHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: HttpClientFactory.CreateDefaultSocketsHandler,
            clientKeyProvider: new AssemblyClientKeyProvider(),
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

        ComposeDictationResult result = await client.ProcessAudioAsync(
            audioData: encoded.Bytes,
            audioDurationSeconds: 2.0,
            mimeType: encoded.MimeType,
            speechDurationSeconds: 1.75,
            mode: OutputMode.Direct,
            skipPolishing: true,
            cancellationToken: ct);

        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result.PromptVersion));
        RecordedWireResponse wire = Assert.Single(recordingHandler.Responses);
        Assert.InRange((int)wire.StatusCode, 200, 299);
        Assert.False(string.IsNullOrWhiteSpace(wire.PromptVersion));
    }

    private static bool IsLiveEnabled() =>
        string.Equals(
            Environment.GetEnvironmentVariable(LiveEnvVar)?.Trim(),
            "1",
            StringComparison.Ordinal);

    private sealed record RecordedWireResponse(HttpStatusCode StatusCode, string? PromptVersion);

    private sealed class HeaderRecordingHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        private readonly Lock _sync = new();
        private readonly List<RecordedWireResponse> _responses = [];

        public IReadOnlyList<RecordedWireResponse> Responses
        {
            get
            {
                lock (_sync)
                {
                    return [.. _responses];
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            string? promptVersion = null;
            if (response.Headers.TryGetValues(ComposeClient.PromptVersionHeaderName, out IEnumerable<string>? values))
            {
                promptVersion = values.FirstOrDefault();
            }

            lock (_sync)
            {
                _responses.Add(new RecordedWireResponse(response.StatusCode, promptVersion));
            }

            return response;
        }
    }
}
