using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Storage;
using Xunit;

namespace Svaram.Tests;

internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;
    public override DateTimeOffset GetUtcNow() => _utcNow;
    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
}

internal sealed class FakeAudioService : IAudioCaptureService
{
    public bool IsRecording { get; private set; }
    public double RecordingDurationSeconds => 2.5;
    public bool MicPermissionGranted { get; set; } = true;
    public bool HasCaptureDevice => true;
    public string DefaultDeviceName => "Test Mic";
    public double[] WaveformLevels { get; } = [0.2, 0.4, 0.6, 0.8, 0.5, 0.3, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.2];
    public AudioCaptureResult? NextResult { get; set; }
    public int AbortSoundCount { get; private set; }
    public int CompletionSoundCount { get; private set; }

    public event Action<double[]>? WaveformUpdated { add { } remove { } }
    public event Action<double>? DurationUpdated { add { } remove { } }
    public event Action<bool>? RecordingStateChanged;
    public event Action? SilenceTimeoutReached { add { } remove { } }
    public event Action<string>? DeviceStateChanged { add { } remove { } }

    public void RefreshPermissionAndDeviceStatus() { }
    public Task<bool> RequestMicrophonePermissionAsync() => Task.FromResult(MicPermissionGranted);
    public void StartRecording() { IsRecording = true; RecordingStateChanged?.Invoke(true); }
    public AudioCaptureResult? StopRecording() { IsRecording = false; RecordingStateChanged?.Invoke(false); return NextResult; }
    public void CancelRecording(bool playAbortSound = true) { IsRecording = false; RecordingStateChanged?.Invoke(false); if (playAbortSound) AbortSoundCount++; }
    public void PlayCompletionSound() => CompletionSoundCount++;
    public void PlayAbortSound() => AbortSoundCount++;
    public void OpenMicrophonePrivacySettings() { }
    public void Dispose() { }
}

internal sealed class FakeGeminiClient : IGeminiClient
{
    public int ProcessAudioCalls { get; private set; }
    public int TransformCalls { get; private set; }
    public void PrewarmConnection(string apiKey) { }
    public Task<List<string>> VerifyApiKeyAsync(string apiKey, CancellationToken ct = default) =>
        Task.FromResult(new List<string> { "gemini-3.5-flash-lite" });

    public Task<GeminiAudioProcessResult> ProcessAudioAsync(
        byte[] audioBytes, string mimeType, string apiKey, string modelId, OutputMode mode,
        bool skipPolishing, string customSystemInstruction, ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms, bool includeCursorContext, bool enableDynamicPersona,
        Action<string>? onStatusUpdate = null, CancellationToken ct = default)
    {
        ProcessAudioCalls++;
        return Task.FromResult(new GeminiAudioProcessResult(
            "check svaram latency",
            "Check `Svaram` end-to-end latency on Windows.",
            "Agent Directive",
            "VS Code · Agent Directive",
            new GeminiUsageMetadata(320, 45, 365)));
    }

    public Task<GeminiSmartTransformResult> SmartTransformTextAsync(
        string sourceText, string apiKey, string modelId, ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms, bool includeCursorContext, bool enableDynamicPersona,
        CancellationToken ct = default)
    {
        TransformCalls++;
        return Task.FromResult(new GeminiSmartTransformResult(
            $"Transformed: {sourceText}", "Agent Directive", "Studio · Agent Directive", new GeminiUsageMetadata(140, 20, 160)));
    }

    public Task<(string TransformedText, GeminiUsageMetadata? Usage)> TransformTextAsync(
        string sourceText, string apiKey, string modelId, OutputMode targetMode, string customSystemInstruction,
        ActiveAppContext appContext, IReadOnlyList<string> dictionaryTerms, bool includeCursorContext,
        bool enableDynamicPersona, CancellationToken ct = default)
    {
        TransformCalls++;
        return Task.FromResult(($"[{targetMode.ShortLabel()}] {sourceText}", (GeminiUsageMetadata?)new GeminiUsageMetadata(120, 30, 150)));
    }
}

public class AppStateAndWin32StorageTests
{
    private static byte[] MakeValidVoicedWav(double seconds = 1.5)
    {
        int samples = (int)(16000 * seconds);
        byte[] pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            short val = (short)(Math.Sin(2.0 * Math.PI * 220.0 * i / 16000.0) * 3200);
            pcm[i * 2] = (byte)(val & 0xFF);
            pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
        }
        return AudioWavProcessor.WrapPcmInWavContainer(pcm);
    }

    [Fact]
    public async Task AppState_FullVoiceCycleAndMicroTapGuardWorkDeterministically()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        var audio = new FakeAudioService();
        var gemini = new FakeGeminiClient();
        using var state = new AppState(
            new InMemorySettingsStore(),
            new InMemorySecureKeyStore("AIzaSyTestKey1234567890"),
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            audio,
            new NullHotkeyService(),
            new NullTextAutomationBridge(),
            gemini,
            timeProvider: clock,
            enableSystemMonitors: false);

        int initialHistoryCount = state.History.Count;
        Assert.Equal(5, initialHistoryCount);

        // Micro-tap (< 0.8s) aborts cleanly without Gemini call
        await state.StartVoiceSessionAsync(true);
        audio.NextResult = new AudioCaptureResult([1, 2, 3], "audio/ogg", MakeValidVoicedWav(0.3), 0.3, false, -50, -55);
        await state.FinishVoiceSessionAsync();
        Assert.Equal(0, gemini.ProcessAudioCalls);
        Assert.Equal(1, audio.AbortSoundCount);

        // Real 2.0s speech produces history card + usage event
        byte[] wav = MakeValidVoicedWav(2.0);
        (byte[] ogg, string mime) = AudioWavProcessor.EncodeWavToOggOpusOrFallback(wav);
        await state.StartVoiceSessionAsync(true);
        audio.NextResult = new AudioCaptureResult(ogg, mime, wav, 2.0, true, -10, -24);
        await state.FinishVoiceSessionAsync();

        Assert.Equal(1, gemini.ProcessAudioCalls);
        Assert.Equal(initialHistoryCount + 1, state.History.Count);
        Assert.Equal("Check `Svaram` end-to-end latency on Windows.", state.History[0].DisplayedText);
        Assert.True(state.TodayUsage.SessionCount >= 3);
    }

    [Fact]
    public void AppState_PurgesExpiredRecordsAndSanitizesDictionaryBlacklist()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        var oldRec = new DictationRecord
        {
            Timestamp = clock.GetUtcNow().AddHours(-3),
            DurationSeconds = 5,
            OriginalTranscript = "old note",
            ActiveMode = OutputMode.Polish
        };
        oldRec.SetVariant(OutputMode.Polish, "Old note.");

        using var state = new AppState(
            new InMemorySettingsStore(new SettingsSnapshot
            {
                HasSeededStarterHistory = true,
                HistoryRetention = HistoryRetentionOption.OneHour
            }),
            new InMemorySecureKeyStore("AIzaSyTestKey1234567890"),
            new InMemoryHistoryStore([oldRec]),
            new InMemoryUsageStore(),
            new FakeAudioService(),
            new NullHotkeyService(),
            new NullTextAutomationBridge(),
            new FakeGeminiClient(),
            timeProvider: clock,
            enableSystemMonitors: false);

        Assert.Empty(state.History);
        Assert.False(state.AddDictionaryTerm("Wispr Flow"));
        Assert.False(state.AddDictionaryTerm("gemini 3.8 flash"));
        Assert.True(state.AddDictionaryTerm("Velopack"));
    }

    [Fact]
    public async Task AppState_PersistsCustomPromptsAndSwitchesVariants()
    {
        var settingsStore = new InMemorySettingsStore();
        var gemini = new FakeGeminiClient();
        using var state = new AppState(
            settingsStore,
            new InMemorySecureKeyStore("AIzaSyTestKey1234567890"),
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            new FakeAudioService(),
            new NullHotkeyService(),
            new NullTextAutomationBridge(),
            gemini,
            enableSystemMonitors: false);

        state.SetInstruction("Always respond concisely in 1 bullet.", OutputMode.KeyPoints);
        Assert.Equal("custom_template", state.SelectedPresetId(OutputMode.KeyPoints));
        Assert.Contains("Always respond concisely", settingsStore.Load().CustomPrompts[OutputMode.KeyPoints.StorageKey()]);

        Guid id = state.History[0].Id;
        await state.SelectOrGenerateVariantAsync(id, OutputMode.Direct);
        Assert.Equal(0, gemini.TransformCalls);
        Assert.Equal(state.History[0].OriginalTranscript, state.History[0].DisplayedText);

        await state.SelectOrGenerateVariantAsync(id, OutputMode.Formal);
        Assert.Equal(1, gemini.TransformCalls);
        Assert.StartsWith("[Formal]", state.History[0].DisplayedText);
    }

    [Fact]
    public void DpapiAndJsonStores_Roundtrip1500RecordsWithinBudget()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"svaram_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var keyStore = new DpapiSecureKeyStore(tempDir);
            keyStore.SaveApiKey("AIzaSySecretRoundtrip987654321");
            Assert.Equal("AIzaSySecretRoundtrip987654321", keyStore.LoadApiKey());

            var historyStore = new JsonHistoryStore(tempDir);
            var batch = new List<DictationRecord>(1500);
            for (int i = 0; i < 1500; i++)
            {
                var r = new DictationRecord
                {
                    Timestamp = DateTimeOffset.UtcNow.AddMinutes(-i),
                    DurationSeconds = 12,
                    OriginalTranscript = $"Dictation number {i}",
                    ActiveMode = OutputMode.SmartContextual
                };
                r.SetVariant(OutputMode.SmartContextual, $"Formatted dictation {i}");
                batch.Add(r);
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            historyStore.Save(batch);
            List<DictationRecord> loaded = historyStore.Load();
            sw.Stop();

            Assert.Equal(1500, loaded.Count);
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Expected <2000ms for 1500 records, took {sw.ElapsedMilliseconds}ms");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
