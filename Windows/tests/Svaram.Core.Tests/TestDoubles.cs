using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Svaram.Core.Audio;
using Svaram.Core.Models;
using Svaram.Core.Services;

namespace Svaram.Core.Tests;

internal sealed class InMemoryDataStore : ISvaramDataStore, IExchangeRateStore
{
    public AppSettings Settings { get; set; } = new();
    public List<DictationRecord>? History { get; set; }
    public List<UsageEvent>? Usage { get; set; }
    public double CachedRate { get; set; } = ExchangeRateService.DefaultFallbackUsdToInrRate;
    public DateTimeOffset? LastUpdatedAt { get; set; }

    public AppSettings LoadSettings() => Settings;
    public void SaveSettings(AppSettings settings) => Settings = settings;
    public IReadOnlyList<DictationRecord>? LoadHistory() => History?.ToList();
    public void SaveHistory(IReadOnlyList<DictationRecord> records) => History = records.ToList();
    public IReadOnlyList<UsageEvent>? LoadUsage() => Usage?.ToList();
    public void SaveUsage(IReadOnlyList<UsageEvent> events) => Usage = events.ToList();
    public Task FlushAsync() => Task.CompletedTask;

    public double LoadCachedRate() => CachedRate;
    public DateTimeOffset? LoadLastUpdatedAt() => LastUpdatedAt;
    public void SaveCachedRate(double rate, DateTimeOffset updatedAt)
    {
        CachedRate = rate;
        LastUpdatedAt = updatedAt;
    }
}

internal sealed class InMemoryKeyStore : ISecureKeyStore
{
    private string? _key;

    public InMemoryKeyStore(string? initial = null) => _key = initial;

    public string? LoadApiKey() => _key;
    public void SaveApiKey(string apiKey) => _key = apiKey;
    public void DeleteApiKey() => _key = null;
}

internal sealed class MockAudioCaptureService : IAudioCaptureService
{
    public bool IsRecording { get; private set; }
    public bool MicPermissionGranted { get; set; } = true;
    public bool HasInputDevice { get; set; } = true;
    public IReadOnlyList<double> WaveformLevels { get; set; } = Enumerable.Repeat(0.25, 14).ToArray();
    public CapturedAudioData? NextStopResult { get; set; }
    public bool AbortSoundPlayed { get; private set; }
    public bool CompletionSoundPlayed { get; private set; }
    public bool CancelCalled { get; private set; }
    public bool MicPermissionPromptResult { get; set; } = true;

    public event Action<IReadOnlyList<double>>? WaveformUpdated;
    public event Action? SilenceTimeout;
    public event Action<string>? RecordingInterrupted;

    public Task<bool> RequestMicrophonePermissionAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MicPermissionGranted = MicPermissionPromptResult;
        return Task.FromResult(MicPermissionPromptResult);
    }

    public void StartRecording()
    {
        AbortSoundPlayed = false;
        CompletionSoundPlayed = false;
        CancelCalled = false;
        IsRecording = true;
        WaveformUpdated?.Invoke(WaveformLevels);
    }

    public CapturedAudioData? StopRecording()
    {
        IsRecording = false;
        return NextStopResult;
    }

    public void CancelRecording(bool playAbortSound = false)
    {
        IsRecording = false;
        CancelCalled = true;
        if (playAbortSound)
        {
            AbortSoundPlayed = true;
        }
    }

    public void PlayCompletionSound() => CompletionSoundPlayed = true;
    public void PlayAbortSound() => AbortSoundPlayed = true;
    public void TriggerSilenceTimeout() => SilenceTimeout?.Invoke();
    public void TriggerRecordingInterrupted(string reason) => RecordingInterrupted?.Invoke(reason);
}

internal sealed class MockContextBridge : IContextBridge
{
    public ActiveAppContext NextContext { get; set; } = ActiveAppContext.Create("Cursor", windowTitle: "Program.cs — Svaram", documentName: "Program.cs");
    public string Diagnostics { get; set; } = "Mock UIA Bridge";

    public ActiveAppContext CaptureContext() => NextContext;
    public string BuildDiagnosticsReport() => Diagnostics;
}

internal sealed class MockTextInserter : ITextInserter
{
    public List<(string Text, ActiveAppContext Context, bool RestoreClipboard)> Calls { get; } = [];
    public bool ReturnResult { get; set; } = true;

    public Task<bool> PasteTextAsync(string text, ActiveAppContext targetContext, bool restoreClipboard, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls.Add((text, targetContext, restoreClipboard));
        return Task.FromResult(ReturnResult);
    }
}

internal sealed class MockClipboardService : IClipboardService
{
    public string? Text { get; set; }
    public List<string> SetHistory { get; } = [];

    public void SetText(string text)
    {
        Text = text;
        SetHistory.Add(text);
    }

    public string? GetText() => Text;
}

internal sealed class MockHotkeyService : IHotkeyService
{
    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
    public bool IsHookHealthy { get; set; } = true;
    public Func<bool>? IsCurrentlyRecording { get; set; }
    public Func<bool>? IsSessionActive { get; set; }
    public bool Started { get; private set; }

    public event Action? StartRecordingRequested;
    public event Action? StopRecordingRequested;
    public event Action? CancelRecordingRequested;

    public void Start() => Started = true;
    public void Stop() => Started = false;
    public void EmitStart() => StartRecordingRequested?.Invoke();
    public void EmitStop() => StopRecordingRequested?.Invoke();
    public void EmitCancel() => CancelRecordingRequested?.Invoke();
}

internal sealed class MockStartupRegistration : IStartupRegistration
{
    public bool IsSupported => true;
    public bool LastEnabled { get; private set; }
    public void SetEnabled(bool enabled) => LastEnabled = enabled;
}

internal sealed record RecordedHttpRequest(
    string Url,
    string Method,
    IReadOnlyDictionary<string, string> Headers,
    string BodyText)
{
    public JsonDocument? TryParseJsonBody()
    {
        if (string.IsNullOrWhiteSpace(BodyText))
        {
            return null;
        }
        try
        {
            return JsonDocument.Parse(BodyText);
        }
        catch
        {
            return null;
        }
    }
}

internal sealed class MockHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<int, HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> _responder;
    private int _callCount;

    public ConcurrentQueue<RecordedHttpRequest> Requests { get; } = new();

    public MockHttpMessageHandler(Func<int, HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public static MockHttpMessageHandler Sync(Func<int, HttpRequestMessage, string, (HttpStatusCode Status, string MediaType, string Content)> responder)
    {
        return new MockHttpMessageHandler((idx, req, body, _) =>
        {
            (HttpStatusCode status, string mediaType, string content) = responder(idx, req, body);
            string baseMediaType = mediaType.Split(';')[0].Trim();
            var msg = new HttpResponseMessage(status)
            {
                Content = new StringContent(content, Encoding.UTF8, baseMediaType)
            };
            return Task.FromResult(msg);
        });
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string bodyText = request.Content != null
            ? await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
            : string.Empty;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, IEnumerable<string>> h in request.Headers)
        {
            headers[h.Key] = string.Join(", ", h.Value);
        }

        Requests.Enqueue(new RecordedHttpRequest(
            request.RequestUri?.ToString() ?? string.Empty,
            request.Method.Method,
            headers,
            bodyText));

        int idx = Interlocked.Increment(ref _callCount);
        return await _responder(idx, request, bodyText, cancellationToken).ConfigureAwait(false);
    }

    public static string MakeGeminiCandidateJson(
        string text,
        int promptTokens = 180,
        int candidateTokens = 32,
        int thoughtsTokens = 0,
        string? thoughtLeak = null)
    {
        var parts = new List<object>();
        if (!string.IsNullOrEmpty(thoughtLeak))
        {
            parts.Add(new { thought = true, text = thoughtLeak });
        }
        parts.Add(new { text });

        return JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new { content = new { parts } }
            },
            usageMetadata = new
            {
                promptTokenCount = promptTokens,
                candidatesTokenCount = candidateTokens,
                thoughtsTokenCount = thoughtsTokens,
                totalTokenCount = promptTokens + candidateTokens + thoughtsTokens
            }
        });
    }

    public static string MakeGeminiSseStream(
        IEnumerable<(string Text, bool IncludeThought)> chunks,
        int promptTokens = 310,
        int candidateTokens = 52,
        int thoughtsTokens = 9)
    {
        var sb = new StringBuilder();
        var chunkList = chunks.ToList();
        for (int i = 0; i < chunkList.Count; i++)
        {
            var (text, includeThought) = chunkList[i];
            var parts = new List<object>();
            if (includeThought)
            {
                parts.Add(new { thought = true, text = $"INTERNAL_THOUGHT_LEAK_{i}" });
            }
            parts.Add(new { text });

            object payload = i == chunkList.Count - 1
                ? new
                {
                    candidates = new[] { new { content = new { parts } } },
                    usageMetadata = new
                    {
                        promptTokenCount = promptTokens,
                        candidatesTokenCount = candidateTokens,
                        thoughtsTokenCount = thoughtsTokens,
                        totalTokenCount = promptTokens + candidateTokens + thoughtsTokens
                    }
                }
                : new
                {
                    candidates = new[] { new { content = new { parts } } }
                };

            sb.Append("data: ").Append(JsonSerializer.Serialize(payload)).Append("\n\n");
        }
        return sb.ToString();
    }
}

internal static class TestFixtures
{
    public static short[] GenerateSineWave(double frequencyHz = 440.0, double durationSeconds = 1.2, short amplitude = 8000, int sampleRate = 16000)
    {
        int count = (int)Math.Round(durationSeconds * sampleRate);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            samples[i] = (short)(amplitude * Math.Sin(2.0 * Math.PI * frequencyHz * i / sampleRate));
        }
        return samples;
    }

    public static SvaramCoordinator CreateCoordinator(
        InMemoryDataStore? store = null,
        InMemoryKeyStore? keyStore = null,
        MockAudioCaptureService? audio = null,
        MockContextBridge? context = null,
        MockTextInserter? inserter = null,
        MockClipboardService? clipboard = null,
        MockHotkeyService? hotkey = null,
        MockStartupRegistration? startup = null,
        MockHttpMessageHandler? httpHandler = null)
    {
        store ??= new InMemoryDataStore();
        keyStore ??= new InMemoryKeyStore("AIzaMockTestKey12345");
        audio ??= new MockAudioCaptureService();
        context ??= new MockContextBridge();
        inserter ??= new MockTextInserter();
        clipboard ??= new MockClipboardService();
        hotkey ??= new MockHotkeyService();
        startup ??= new MockStartupRegistration();
        httpHandler ??= MockHttpMessageHandler.Sync((_, _, _) => (HttpStatusCode.OK, "application/json", "{}"));

        var http = new HttpClient(httpHandler);
        var gemini = new GeminiService(http);
        var fx = new ExchangeRateService(store, http);

        return new SvaramCoordinator(
            store: store,
            keyStore: keyStore,
            audio: audio,
            contextBridge: context,
            textInserter: inserter,
            clipboard: clipboard,
            hotkey: hotkey,
            startup: startup,
            gemini: gemini,
            fx: fx,
            uiDispatch: a => a(),
            enableBackgroundLoops: false,
            currentProcessIdProvider: () => 99999);
    }

    public static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 4000)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                throw new TimeoutException($"Timed out after {timeoutMs}ms waiting for condition.");
            }
            await Task.Delay(10);
        }
    }
}
