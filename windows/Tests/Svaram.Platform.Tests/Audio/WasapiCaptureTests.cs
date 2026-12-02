using System.Buffers.Binary;
using Microsoft.Extensions.Time.Testing;
using Svaram.Audio;
using Xunit;

namespace Svaram.Platform.Tests.Audio;

/// <summary>Verifies WASAPI capture lifecycle, endpoint fallback, format resampling, VAD/metering, device loss, permissions, and calibration logs.</summary>
public sealed class WasapiCaptureTests
{
    /// <summary>Ports Swift audioCaptureServiceLifecycleAndSoundCues: verifies initial resting state, idle stop/cancel guards, and idle disconnect immunity.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AudioCaptureAndCodecTests.audioCaptureServiceLifecycleAndSoundCues")]
    public async Task IdleGuardsResetLevelsAndIgnoreIdleDisconnects()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAudioEndpointEnumerator enumerator = new();
        FakeMicrophonePrivacyReader privacyReader = new() { NextState = MicrophonePermissionState.Granted };
        FakeTimeProvider fakeTime = new();

        using WasapiCapture capture = new(enumerator, privacyReader, fakeTime);

        Assert.False(capture.IsRecording);
        Assert.False(capture.HasDetectedSpeech);
        Assert.Equal(0.0, capture.RecordingDurationSeconds);
        Assert.Equal(AudioDefaults.WaveformBarCount, capture.WaveformLevels.Count);
        Assert.All(capture.WaveformLevels, l => Assert.Equal(AudioDefaults.InitialWaveformLevel, l, precision: 6));
        Assert.Equal("ms-settings:privacy-microphone", WasapiCapture.PrivacySettingsDeepLink);
        Assert.Equal(new Uri("ms-settings:privacy-microphone"), capture.PrivacySettingsUri);

        int interruptedCount = 0;
        int timeoutCount = 0;
        capture.Interrupted += (_, _) => interruptedCount++;
        capture.SilenceTimedOut += (_, _) => timeoutCount++;

        Assert.Null(await capture.StopAsync(ct));
        capture.Cancel();
        Assert.False(capture.IsRecording);

        // Idle endpoint notifications must never raise Interrupted.
        enumerator.RaiseDeviceStateChanged("mic-1", AudioEndpointState.Disabled);
        enumerator.RaiseDefaultDeviceChanged(AudioEndpointFlow.Capture, AudioEndpointRole.Communications, "mic-2");
        enumerator.RaiseDeviceRemoved("mic-1");

        Assert.Equal(0, interruptedCount);
        Assert.Equal(0, timeoutCount);
    }

    /// <summary>Ports Swift setupSteps permission transitions: reads CapabilityAccessManager consent states, probes unknown state, detects E_ACCESSDENIED/INVALIDATED, and exposes deep link.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "SetupFlowTests.setupSteps")]
    public async Task PermissionStateReflectsCapabilityAccessRegistryAndFirstOpenFailures()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeMicrophonePrivacyReader privacyReader = new() { NextState = MicrophonePermissionState.Denied };
        FakeAudioEndpointEnumerator enumerator = new();
        FakeTimeProvider fakeTime = new();

        using WasapiCapture deniedCapture = new(enumerator, privacyReader, fakeTime);
        deniedCapture.RefreshPermissionState();
        Assert.Equal(MicrophonePermissionState.Denied, deniedCapture.PermissionState);
        Assert.Equal(MicrophonePermissionState.Denied, await deniedCapture.RequestPermissionAsync(ct));

        // Flip to Allow and refresh -> Granted.
        privacyReader.NextState = MicrophonePermissionState.Granted;
        deniedCapture.RefreshPermissionState();
        Assert.Equal(MicrophonePermissionState.Granted, deniedCapture.PermissionState);

        // When consent store is Unknown, RequestPermissionAsync probes WASAPI Initialize and surfaces E_ACCESSDENIED as Denied.
        FakeAudioClientSession deniedClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8))
        {
            InitializeException = FakeAudioEndpointEnumerator.CreateComException("Access denied", WasapiHResults.AccessDenied),
        };
        FakeAudioEndpoint deniedEndpoint = new("mic-denied", deniedClient);
        FakeAudioEndpointEnumerator probeEnumerator = new() { ConsoleEndpoint = deniedEndpoint };
        FakeMicrophonePrivacyReader unknownPrivacy = new() { NextState = MicrophonePermissionState.Unknown };

        using WasapiCapture probeCapture = new(probeEnumerator, unknownPrivacy, fakeTime);
        probeCapture.RefreshPermissionState();
        Assert.Equal(MicrophonePermissionState.Unknown, probeCapture.PermissionState);
        Assert.Equal(MicrophonePermissionState.Denied, await probeCapture.RequestPermissionAsync(ct));

        MicrophoneAccessDeniedException deniedEx = await Assert.ThrowsAsync<MicrophoneAccessDeniedException>(() => probeCapture.StartAsync(ct));
        Assert.Equal(new Uri("ms-settings:privacy-microphone"), deniedEx.SettingsUri);
        Assert.False(probeCapture.IsRecording);
        Assert.True(deniedClient.IsDisposed);
        Assert.True(deniedEndpoint.IsDisposed);

        // First-open AUDCLNT_E_DEVICE_INVALIDATED also transitions PermissionState to Denied and exposes settings deep link.
        FakeAudioClientSession invalidatedClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8))
        {
            InitializeException = FakeAudioEndpointEnumerator.CreateComException("Device invalidated", WasapiHResults.AudclntDeviceInvalidated),
        };
        FakeAudioEndpointEnumerator invalidatedEnumerator = new()
        {
            CommunicationsEndpoint = new FakeAudioEndpoint("mic-inv", invalidatedClient),
        };
        using WasapiCapture invCapture = new(invalidatedEnumerator, unknownPrivacy, fakeTime);
        MicrophoneAccessDeniedException invEx = await Assert.ThrowsAsync<MicrophoneAccessDeniedException>(() => invCapture.StartAsync(ct));
        Assert.Equal(MicrophonePermissionState.Denied, invCapture.PermissionState);
        Assert.Equal(new Uri("ms-settings:privacy-microphone"), invEx.SettingsUri);

        // Granted probe succeeds and disposes probe resources.
        FakeAudioClientSession okClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8));
        FakeAudioEndpoint okEndpoint = new("mic-ok", okClient);
        FakeAudioEndpointEnumerator okEnumerator = new() { CommunicationsEndpoint = okEndpoint };
        using WasapiCapture okCapture = new(okEnumerator, unknownPrivacy, fakeTime);
        Assert.Equal(MicrophonePermissionState.Granted, await okCapture.RequestPermissionAsync(ct));
        Assert.True(okClient.IsDisposed);
        Assert.True(okEndpoint.IsDisposed);
    }

    /// <summary>Verifies eCommunications endpoint preference and fallback to eConsole on non-access-denied failure.</summary>
    [Fact(Timeout = 5000)]
    public async Task UsesCommunicationsEndpointFirstAndFallsBackToConsoleEndpoint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // 1. eCommunications succeeds -> eConsole is never requested.
        FakeAudioClientSession commClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 1, 32, 4));
        FakeAudioClientSession consoleClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 1, 32, 4));
        FakeAudioEndpointEnumerator enumComm = new()
        {
            CommunicationsEndpoint = new FakeAudioEndpoint("comm-1", commClient),
            ConsoleEndpoint = new FakeAudioEndpoint("console-1", consoleClient),
        };

        using (WasapiCapture cap = new(enumComm, privacy, fakeTime))
        {
            await cap.StartAsync(ct);
            Assert.True(cap.IsRecording);
            Assert.Equal([(AudioEndpointFlow.Capture, AudioEndpointRole.Communications)], enumComm.RequestedRoles);
            cap.Cancel();
        }

        // 2. eCommunications fails with ERROR_NOT_FOUND -> falls back to eConsole.
        FakeAudioEndpointEnumerator enumFallback = new()
        {
            CommunicationsException = FakeAudioEndpointEnumerator.CreateComException("Not found", WasapiHResults.ErrorNotFound),
            ConsoleEndpoint = new FakeAudioEndpoint("console-2", new FakeAudioClientSession(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8))),
        };

        using (WasapiCapture cap = new(enumFallback, privacy, fakeTime))
        {
            await cap.StartAsync(ct);
            Assert.True(cap.IsRecording);
            Assert.Equal(
                [(AudioEndpointFlow.Capture, AudioEndpointRole.Communications), (AudioEndpointFlow.Capture, AudioEndpointRole.Console)],
                enumFallback.RequestedRoles);
            cap.Cancel();
        }

        // 3. eCommunications throws E_ACCESSDENIED -> fails immediately without trying eConsole.
        FakeAudioEndpointEnumerator enumDenied = new()
        {
            CommunicationsException = FakeAudioEndpointEnumerator.CreateComException("Denied", WasapiHResults.AccessDenied),
            ConsoleEndpoint = new FakeAudioEndpoint("console-3", new FakeAudioClientSession(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 1, 32, 4))),
        };

        using (WasapiCapture cap = new(enumDenied, privacy, fakeTime))
        {
            await Assert.ThrowsAsync<MicrophoneAccessDeniedException>(() => cap.StartAsync(ct));
            Assert.Equal(MicrophonePermissionState.Denied, cap.PermissionState);
            Assert.Equal([(AudioEndpointFlow.Capture, AudioEndpointRole.Communications)], enumDenied.RequestedRoles);
        }

        // 4. Both missing -> throws InvalidOperationException.
        FakeAudioEndpointEnumerator enumNone = new();
        using (WasapiCapture cap = new(enumNone, privacy, fakeTime))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => cap.StartAsync(ct));
            Assert.False(cap.IsRecording);
        }
    }

    /// <summary>Verifies resampling of float32 and int16 across 16/44.1/48/96 kHz and 1/2/6/8 channels to 16 kHz mono WAV with 0.25s trailing silence.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(true, 44_100, 1)]
    [InlineData(true, 44_100, 2)]
    [InlineData(true, 48_000, 1)]
    [InlineData(true, 48_000, 2)]
    [InlineData(true, 48_000, 6)]
    [InlineData(true, 48_000, 8)]
    [InlineData(true, 96_000, 2)]
    [InlineData(false, 44_100, 2)]
    [InlineData(false, 48_000, 2)]
    [InlineData(false, 96_000, 2)]
    [InlineData(false, 16_000, 1)]
    public async Task ConvertsSupportedMixFormatsThroughResamplerTo16kHzMonoInt16Wav(
        bool isFloat32,
        int sampleRateHz,
        int channels)
    {
        AudioSampleFormat sampleFormat = isFloat32 ? AudioSampleFormat.IeeeFloat32 : AudioSampleFormat.PcmInt16;
        CancellationToken ct = TestContext.Current.CancellationToken;
        int bytesPerSample = sampleFormat == AudioSampleFormat.IeeeFloat32 ? 4 : 2;
        AudioMixFormat format = new(sampleFormat, sampleRateHz, channels, bytesPerSample * 8, channels * bytesPerSample);
        FakeAudioClientSession client = new(format);
        FakeAudioEndpoint endpoint = new("mic-fmt", client);
        FakeAudioEndpointEnumerator enumerator = new() { CommunicationsEndpoint = endpoint };
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };
        FakeTimeProvider fakeTime = new();

        using WasapiCapture capture = new(enumerator, privacy, fakeTime);
        await capture.StartAsync(ct);

        const double clipSeconds = 1.0;
        byte[] payload = sampleFormat == AudioSampleFormat.IeeeFloat32
            ? FakeAudioSignalBuilder.BuildSineFloat32(sampleRateHz, channels, clipSeconds, amplitude: 0.45f)
            : FakeAudioSignalBuilder.BuildSineInt16(sampleRateHz, channels, clipSeconds, amplitude: 14_500);

        int framesPerChunk = sampleRateHz / 100; // 10 ms packets
        int bytesPerChunk = framesPerChunk * format.BlockAlign;
        for (int offset = 0; offset < payload.Length; offset += bytesPerChunk)
        {
            int count = Math.Min(bytesPerChunk, payload.Length - offset);
            byte[] slice = payload.AsSpan(offset, count).ToArray();
            client.CaptureClient.EnqueuePacket(slice, count / format.BlockAlign);
            fakeTime.Advance(TimeSpan.FromMilliseconds(10));
        }

        Assert.True(client.CaptureClient.WaitUntilDrained());

        AudioCaptureResult? result = await capture.StopAsync(ct);
        Assert.NotNull(result);
        Assert.False(capture.IsRecording);
        Assert.True(result.HasDetectedSpeech);
        Assert.True(result.Duration >= 0.95);

        ReadOnlySpan<byte> wav = result.WavData.Span;
        WavChunkInfo? fmt = WavCodec.FindChunk("fmt ", wav);
        Assert.NotNull(fmt);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(wav.Slice(fmt.Value.PayloadOffset, 2)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(wav.Slice(fmt.Value.PayloadOffset + 2, 2)));
        Assert.Equal(16_000u, BinaryPrimitives.ReadUInt32LittleEndian(wav.Slice(fmt.Value.PayloadOffset + 4, 4)));
        Assert.Equal(32_000u, BinaryPrimitives.ReadUInt32LittleEndian(wav.Slice(fmt.Value.PayloadOffset + 8, 4)));
        Assert.Equal(16, BinaryPrimitives.ReadUInt16LittleEndian(wav.Slice(fmt.Value.PayloadOffset + 14, 2)));

        double? wavDuration = WavCodec.PcmDurationSeconds(wav);
        Assert.NotNull(wavDuration);
        Assert.InRange(wavDuration.Value, clipSeconds + 0.22, clipSeconds + 0.28);
        Assert.True(PcmSpeechCheck.HasAudibleSpeech(wav));

        // Verify trailing 0.25 s (8,000 bytes) of PCM silence was appended at the tail.
        ReadOnlySpan<byte> trailingSilenceBytes = wav[^8_000..];
        for (int i = 0; i < trailingSilenceBytes.Length; i++)
        {
            Assert.Equal(0, trailingSilenceBytes[i]);
        }

        Assert.True(client.IsStopped);
        Assert.True(client.IsDisposed);
        Assert.True(client.CaptureClient.IsDisposed);
        Assert.True(endpoint.IsDisposed);
        Assert.True(enumerator.AllNotificationRegistrationsDisposed);
    }

    /// <summary>Verifies AUDCLNT_BUFFERFLAGS_SILENT ignores buffer garbage, tiny captures return null, and large multi-channel buffers convert cleanly.</summary>
    [Fact(Timeout = 5000)]
    public async Task HandlesSilentBufferFlagAndTinyCaptureAndLargeMultiChannelBuffer()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // 1. AUDCLNT_BUFFERFLAGS_SILENT produces strictly zero samples even when packet memory contains garbage.
        AudioMixFormat format48Stereo = new(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8);
        FakeAudioClientSession silentClient = new(format48Stereo);
        FakeAudioEndpointEnumerator silentEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-silent", silentClient) };
        using (WasapiCapture cap = new(silentEnum, privacy, fakeTime))
        {
            await cap.StartAsync(ct);
            byte[] garbage = Enumerable.Repeat((byte)0x7F, 480 * 8).ToArray();
            for (int i = 0; i < 60; i++)
            {
                silentClient.CaptureClient.EnqueuePacket(garbage, 480, isSilent: true);
                fakeTime.Advance(TimeSpan.FromMilliseconds(10));
            }

            Assert.True(silentClient.CaptureClient.WaitUntilDrained());
            AudioCaptureResult? res = await cap.StopAsync(ct);
            Assert.NotNull(res);
            Assert.False(res.HasDetectedSpeech);
            Assert.False(PcmSpeechCheck.HasAudibleSpeech(res.WavData.Span));

            WavChunkInfo? dataChunk = WavCodec.FindDataChunk(res.WavData.Span);
            Assert.NotNull(dataChunk);
            ReadOnlySpan<byte> pcm = res.WavData.Span.Slice(dataChunk.Value.PayloadOffset, (int)dataChunk.Value.PayloadSize);
            foreach (byte b in pcm)
            {
                Assert.Equal(0, b);
            }
        }

        // 2. Capture <= 1024 bytes (e.g. 20 ms = 320 samples = 640 bytes + 44 header = 684 bytes) returns null.
        AudioMixFormat format16Mono = new(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 2);
        FakeAudioClientSession tinyClient = new(format16Mono);
        FakeAudioEndpointEnumerator tinyEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-tiny", tinyClient) };
        using (WasapiCapture cap = new(tinyEnum, privacy, fakeTime))
        {
            await cap.StartAsync(ct);
            tinyClient.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.02), 320);
            Assert.True(tinyClient.CaptureClient.WaitUntilDrained());
            Assert.Null(await cap.StopAsync(ct));
        }

        // 3. Larger 5-second 96 kHz 8-channel float32 capture resamples accurately.
        AudioMixFormat format96x8 = new(AudioSampleFormat.IeeeFloat32, 96_000, 8, 32, 32);
        FakeAudioClientSession bigClient = new(format96x8);
        FakeAudioEndpointEnumerator bigEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-big", bigClient) };
        using (WasapiCapture cap = new(bigEnum, privacy, fakeTime))
        {
            await cap.StartAsync(ct);
            byte[] halfSec = FakeAudioSignalBuilder.BuildSineFloat32(96_000, 8, 0.5, amplitude: 0.4f);
            for (int i = 0; i < 10; i++)
            {
                bigClient.CaptureClient.EnqueuePacket(halfSec, 48_000);
                fakeTime.Advance(TimeSpan.FromMilliseconds(500));
            }

            Assert.True(bigClient.CaptureClient.WaitUntilDrained());
            AudioCaptureResult? res = await cap.StopAsync(ct);
            Assert.NotNull(res);
            double? dur = WavCodec.PcmDurationSeconds(res.WavData.Span);
            Assert.NotNull(dur);
            Assert.InRange(dur.Value, 5.20, 5.30);
        }
    }

    /// <summary>Verifies unsupported mix formats fail cleanly and release COM objects.</summary>
    [Fact(Timeout = 5000)]
    public async Task RejectsUnsupportedMixFormatCleanlyWithoutLeakingEndpoint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAudioClientSession badClient = new(new AudioMixFormat(AudioSampleFormat.Unknown, 48_000, 2, 24, 6));
        FakeAudioEndpoint badEndpoint = new("mic-bad", badClient);
        FakeAudioEndpointEnumerator enumerator = new() { CommunicationsEndpoint = badEndpoint };
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };
        FakeTimeProvider fakeTime = new();

        using WasapiCapture capture = new(enumerator, privacy, fakeTime);
        await Assert.ThrowsAsync<NotSupportedException>(() => capture.StartAsync(ct));
        Assert.False(capture.IsRecording);
        Assert.True(badClient.IsDisposed);
        Assert.True(badEndpoint.IsDisposed);
    }

    /// <summary>Verifies 30 Hz meter levels, 0.22s chime suppression, 3-frame VAD trigger, and 4.0s silence timeout.</summary>
    [Fact(Timeout = 5000)]
    public async Task Emits30HzMeterLevelsSuppressesChimeTransientAndFiresSilenceTimeoutAt4Seconds()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AudioMixFormat format16Mono = new(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 2);
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // Part A: Loud frame before 0.22s followed by silence until 4.0s triggers SilenceTimedOut.
        FakeAudioClientSession clientA = new(format16Mono);
        FakeAudioEndpointEnumerator enumA = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-a", clientA) };
        using (WasapiCapture cap = new(enumA, privacy, fakeTime))
        {
            List<IReadOnlyList<double>> levelSnapshots = [];
            TaskCompletionSource timedOutTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            cap.LevelsChanged += (_, levels) => levelSnapshots.Add(levels);
            cap.SilenceTimedOut += (_, _) => timedOutTcs.TrySetResult();

            await cap.StartAsync(ct);

            byte[] loud33ms = FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.033, amplitude: 20_000);
            byte[] silent33ms = new byte[528 * 2];

            // Push 5 loud frames inside chime window (0..0.165s) -> must NOT count as speech.
            for (int i = 0; i < 5; i++)
            {
                clientA.CaptureClient.EnqueuePacket(loud33ms, 528);
                fakeTime.Advance(TimeSpan.FromMilliseconds(33));
            }

            Assert.True(clientA.CaptureClient.WaitUntilDrained());
            Assert.False(cap.HasDetectedSpeech);
            Assert.NotEmpty(levelSnapshots);

            // Advance silence past 4.0s -> SilenceTimedOut fires.
            for (int i = 0; i < 120 && !timedOutTcs.Task.IsCompleted; i++)
            {
                clientA.CaptureClient.EnqueuePacket(silent33ms, 528);
                fakeTime.Advance(TimeSpan.FromMilliseconds(33));
                clientA.CaptureClient.WaitUntilDrained();
            }

            await timedOutTcs.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            Assert.False(cap.IsRecording);
            Assert.All(cap.WaveformLevels, l => Assert.Equal(AudioDefaults.InitialWaveformLevel, l, precision: 6));
            Assert.Null(await cap.StopAsync(ct));
        }

        // Part B: Three consecutive voiced frames past 0.22s prevent 4.0s silence timeout even during subsequent 10s silence.
        FakeAudioClientSession clientB = new(format16Mono);
        FakeAudioEndpointEnumerator enumB = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-b", clientB) };
        using (WasapiCapture cap = new(enumB, privacy, fakeTime))
        {
            bool timedOut = false;
            cap.SilenceTimedOut += (_, _) => timedOut = true;

            await cap.StartAsync(ct);
            byte[] silent33ms = new byte[528 * 2];
            byte[] loud33ms = FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.033, amplitude: 16_000);

            for (int i = 0; i < 8; i++)
            {
                clientB.CaptureClient.EnqueuePacket(silent33ms, 528);
                fakeTime.Advance(TimeSpan.FromMilliseconds(33));
            }

            for (int i = 0; i < 4; i++)
            {
                clientB.CaptureClient.EnqueuePacket(loud33ms, 528);
                fakeTime.Advance(TimeSpan.FromMilliseconds(33));
            }

            Assert.True(clientB.CaptureClient.WaitUntilDrained());
            fakeTime.Advance(TimeSpan.FromSeconds(10));
            clientB.CaptureClient.EnqueuePacket(silent33ms, 528);
            Assert.True(clientB.CaptureClient.WaitUntilDrained());

            Assert.False(timedOut);
            Assert.True(cap.HasDetectedSpeech);
            AudioCaptureResult? res = await cap.StopAsync(ct);
            Assert.NotNull(res);
            Assert.True(res.HasDetectedSpeech);
        }
    }

    /// <summary>Verifies Cancel discards buffered audio, resets waveform levels, and leaves StopAsync returning null.</summary>
    [Fact(Timeout = 5000)]
    public async Task CancelDiscardsAudioResetsWaveformAndLeavesStopReturningNull()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AudioMixFormat format = new(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8);
        FakeAudioClientSession client = new(format);
        FakeAudioEndpointEnumerator enumerator = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-cancel", client) };
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };
        FakeTimeProvider fakeTime = new();

        using WasapiCapture capture = new(enumerator, privacy, fakeTime);
        int interrupted = 0;
        capture.Interrupted += (_, _) => interrupted++;

        await capture.StartAsync(ct);
        client.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineFloat32(48_000, 2, 0.6), 48_000 * 6 / 10);
        fakeTime.Advance(TimeSpan.FromMilliseconds(600));
        Assert.True(client.CaptureClient.WaitUntilDrained());

        capture.Cancel();
        Assert.False(capture.IsRecording);
        Assert.Equal(0, interrupted);
        Assert.All(capture.WaveformLevels, l => Assert.Equal(AudioDefaults.InitialWaveformLevel, l, precision: 6));
        Assert.Null(await capture.StopAsync(ct));
        Assert.True(client.IsStopped);
        Assert.True(client.IsDisposed);
    }

    /// <summary>Verifies mid-operation cancellation, double stop/cancel, and dispose safety without deadlocks or leaks.</summary>
    [Fact(Timeout = 5000)]
    public async Task CancellationMidOperationAbortsStartAndStopCleanlyAndReleasesResources()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AudioMixFormat format = new(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8);
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        using CancellationTokenSource preCancelled = new();
        await preCancelled.CancelAsync();

        FakeAudioEndpointEnumerator enumerator = new()
        {
            CommunicationsEndpoint = new FakeAudioEndpoint("mic-1", new FakeAudioClientSession(format)),
        };

        using (WasapiCapture capture = new(enumerator, privacy, fakeTime))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.RequestPermissionAsync(preCancelled.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.StartAsync(preCancelled.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.StopAsync(preCancelled.Token));
        }

        // Cancel mid-StartAsync while Initialize is running.
        using CancellationTokenSource midStartCts = new();
        FakeAudioClientSession slowInitClient = new(format)
        {
            OnBeforeInitialize = () => midStartCts.Cancel(),
        };
        FakeAudioEndpoint slowEndpoint = new("mic-slow", slowInitClient);
        FakeAudioEndpointEnumerator slowEnum = new() { CommunicationsEndpoint = slowEndpoint };

        using (WasapiCapture capture = new(slowEnum, privacy, fakeTime))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.StartAsync(midStartCts.Token));
            Assert.False(capture.IsRecording);
            Assert.True(slowInitClient.IsDisposed);
            Assert.True(slowEndpoint.IsDisposed);
        }

        // Double StopAsync and Dispose mid-recording are safe.
        FakeAudioClientSession activeClient = new(format);
        FakeAudioEndpointEnumerator activeEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-active", activeClient) };
        WasapiCapture cap2 = new(activeEnum, privacy, fakeTime);
        await cap2.StartAsync(ct);
        activeClient.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineFloat32(48_000, 2, 0.5), 24_000);
        fakeTime.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(activeClient.CaptureClient.WaitUntilDrained());

        AudioCaptureResult? firstStop = await cap2.StopAsync(ct);
        AudioCaptureResult? secondStop = await cap2.StopAsync(ct);
        Assert.NotNull(firstStop);
        Assert.Null(secondStop);

        await cap2.StartAsync(ct);
        cap2.Dispose();
        cap2.Dispose();
        cap2.Cancel();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => cap2.StartAsync(ct));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => cap2.StopAsync(ct));
    }

    /// <summary>Verifies device loss via IMMNotificationClient and AUDCLNT_E_DEVICE_INVALIDATED raises Interrupted once while unrelated devices do not.</summary>
    [Fact(Timeout = 5000)]
    public async Task DeviceLossMidRecordingRaisesInterruptedOnceAndCleansUp()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AudioMixFormat format = new(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8);
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // 1. Unrelated endpoint & render default changes do NOT interrupt; active endpoint Disabled interrupts once.
        FakeAudioClientSession client1 = new(format);
        FakeAudioEndpoint endpoint1 = new("mic-active-1", client1);
        FakeAudioEndpointEnumerator enum1 = new() { CommunicationsEndpoint = endpoint1 };

        using (WasapiCapture cap = new(enum1, privacy, fakeTime))
        {
            int interruptedCount = 0;
            TaskCompletionSource interruptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            cap.Interrupted += (_, _) =>
            {
                Interlocked.Increment(ref interruptedCount);
                interruptedTcs.TrySetResult();
            };

            await cap.StartAsync(ct);

            enum1.RaiseDeviceStateChanged("mic-other", AudioEndpointState.Disabled);
            enum1.RaiseDeviceStateChanged("mic-active-1", AudioEndpointState.Active);
            enum1.RaiseDefaultDeviceChanged(AudioEndpointFlow.Render, AudioEndpointRole.Console, "speaker-2");
            enum1.RaiseDefaultDeviceChanged(AudioEndpointFlow.Capture, AudioEndpointRole.Communications, "mic-active-1");
            Assert.True(cap.IsRecording);
            Assert.Equal(0, interruptedCount);

            enum1.RaiseDeviceStateChanged("mic-active-1", AudioEndpointState.Unplugged);
            // Second notification in same session must NOT raise Interrupted twice.
            enum1.RaiseDeviceRemoved("mic-active-1");

            await interruptedTcs.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            Assert.Equal(1, interruptedCount);
            Assert.False(cap.IsRecording);
            Assert.All(cap.WaveformLevels, l => Assert.Equal(AudioDefaults.InitialWaveformLevel, l, precision: 6));
            Assert.Null(await cap.StopAsync(ct));
        }

        // 2. Capture default device switch raises Interrupted.
        FakeAudioClientSession client2 = new(format);
        FakeAudioEndpointEnumerator enum2 = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-active-2", client2) };
        using (WasapiCapture cap = new(enum2, privacy, fakeTime))
        {
            TaskCompletionSource interruptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            cap.Interrupted += (_, _) => interruptedTcs.TrySetResult();
            await cap.StartAsync(ct);

            enum2.RaiseDefaultDeviceChanged(AudioEndpointFlow.Capture, AudioEndpointRole.Communications, "mic-bluetooth");
            await interruptedTcs.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            Assert.False(cap.IsRecording);
        }

        // 3. AUDCLNT_E_DEVICE_INVALIDATED mid-stream raises Interrupted once.
        FakeAudioClientSession client3 = new(format);
        FakeAudioEndpointEnumerator enum3 = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-active-3", client3) };
        using (WasapiCapture cap = new(enum3, privacy, fakeTime))
        {
            int interruptedCount = 0;
            TaskCompletionSource interruptedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            cap.Interrupted += (_, _) =>
            {
                Interlocked.Increment(ref interruptedCount);
                interruptedTcs.TrySetResult();
            };

            await cap.StartAsync(ct);
            client3.CaptureClient.EnqueueError(FakeAudioEndpointEnumerator.CreateComException("Invalidated", WasapiHResults.AudclntDeviceInvalidated));

            await interruptedTcs.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            Assert.Equal(1, interruptedCount);
            Assert.False(cap.IsRecording);
        }
    }

    /// <summary>Verifies VAD calibration logging stays silent by default and logs levels/counts only when env var is enabled.</summary>
    [Fact(Timeout = 5000)]
    public async Task VadCalibrationLogRespectsEnvVarAndEmitsLevelsWithoutAudioData()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AudioMixFormat format = new(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 2);
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // Disabled when env var absent.
        List<WasapiCalibrationLogEvent> offEvents = [];
        FakeAudioClientSession clientOff = new(format);
        FakeAudioEndpointEnumerator enumOff = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-off", clientOff) };
        using (WasapiCapture cap = new(enumOff, privacy, fakeTime, _ => null, offEvents.Add))
        {
            await cap.StartAsync(ct);
            clientOff.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.35), 5600);
            fakeTime.Advance(TimeSpan.FromMilliseconds(350));
            Assert.True(clientOff.CaptureClient.WaitUntilDrained());
            await cap.StopAsync(ct);
        }

        Assert.Empty(offEvents);

        // Enabled when SVARAM_VAD_CALIBRATION_LOG=1.
        List<WasapiCalibrationLogEvent> onEvents = [];
        FakeAudioClientSession clientOn = new(format);
        FakeAudioEndpointEnumerator enumOn = new() { CommunicationsEndpoint = new FakeAudioEndpoint("SecretUserMicName", clientOn) };
        using (WasapiCapture cap = new(
            enumOn,
            privacy,
            fakeTime,
            name => name == WasapiCapture.VadCalibrationEnvironmentVariable ? "1" : null,
            onEvents.Add))
        {
            await cap.StartAsync(ct);
            clientOn.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.35), 5600);
            fakeTime.Advance(TimeSpan.FromMilliseconds(350));
            Assert.True(clientOn.CaptureClient.WaitUntilDrained());
            await cap.StopAsync(ct);
        }

        Assert.NotEmpty(onEvents);
        Assert.All(onEvents, e =>
        {
            Assert.Equal(16_000, e.InputSampleRateHz);
            Assert.Equal(1, e.InputChannels);
            Assert.InRange(e.AveragePowerDbfs, -160.0f, 0.0f);
            Assert.InRange(e.PeakPowerDbfs, -160.0f, 0.0f);
            Assert.DoesNotContain("SecretUserMicName", e.EventName, StringComparison.OrdinalIgnoreCase);
        });
    }

    /// <summary>Verifies 4.0s silence watchdog fires when FakeTimeProvider advances without any incoming audio packets.</summary>
    [Fact(Timeout = 5000)]
    public async Task WatchdogSilenceTimeoutFiresAt4SecondsWithZeroAudioPackets()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAudioClientSession client = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 8));
        FakeAudioEndpointEnumerator enumerator = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-stall", client) };
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };
        FakeTimeProvider fakeTime = new();

        using WasapiCapture capture = new(enumerator, privacy, fakeTime);
        TaskCompletionSource timedOutTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        capture.SilenceTimedOut += (_, _) => timedOutTcs.TrySetResult();

        await capture.StartAsync(ct);
        fakeTime.Advance(TimeSpan.FromSeconds(3.99));
        Assert.False(timedOutTcs.Task.IsCompleted);
        Assert.True(capture.IsRecording);

        fakeTime.Advance(TimeSpan.FromMilliseconds(20));
        await timedOutTcs.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
        Assert.False(capture.IsRecording);
        Assert.Null(await capture.StopAsync(ct));
    }

    /// <summary>Verifies padded BlockAlign strides, non-finite float samples, empty packets, eCommunications invalidation fallback, and sequential session reuse.</summary>
    [Fact(Timeout = 5000)]
    public async Task HandlesNonPackedBlockAlignNonFiniteFloatsEmptyPacketsAndFallbackReuse()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider fakeTime = new();
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };

        // Padded BlockAlign (12 bytes per 2-ch float32 frame) + NaN/Inf samples + 0-frame packet.
        AudioMixFormat paddedFormat = new(AudioSampleFormat.IeeeFloat32, 48_000, 2, 32, 12);
        FakeAudioClientSession paddedClient = new(paddedFormat);
        FakeAudioEndpointEnumerator enumerator = new()
        {
            CommunicationsEndpoint = new FakeAudioEndpoint("mic-comm-inv", new FakeAudioClientSession(paddedFormat)
            {
                InitializeException = FakeAudioEndpointEnumerator.CreateComException("Invalidated", WasapiHResults.AudclntDeviceInvalidated),
            }),
            ConsoleEndpoint = new FakeAudioEndpoint("mic-console-ok", paddedClient),
        };

        using WasapiCapture capture = new(enumerator, privacy, fakeTime);
        await capture.StartAsync(ct);

        // Build 48000 frames (1.0s) with 12-byte stride, sprinkling NaN/Infinity on early frames.
        const int frames = 48_000;
        byte[] paddedBytes = new byte[frames * 12];
        for (int f = 0; f < frames; f++)
        {
            float sample = f < 10
                ? (f % 2 == 0 ? float.NaN : float.PositiveInfinity)
                : 0.45f * MathF.Sin((float)(2.0 * Math.PI * 440.0 * f / 48_000.0));
            int bits = BitConverter.SingleToInt32Bits(sample);
            int offset = f * 12;
            BinaryPrimitives.WriteInt32LittleEndian(paddedBytes.AsSpan(offset, 4), bits);
            BinaryPrimitives.WriteInt32LittleEndian(paddedBytes.AsSpan(offset + 4, 4), bits);
        }

        paddedClient.CaptureClient.EnqueuePacket([], 0);
        paddedClient.CaptureClient.EnqueuePacket(paddedBytes, frames);
        fakeTime.Advance(TimeSpan.FromSeconds(1));
        Assert.True(paddedClient.CaptureClient.WaitUntilDrained());

        AudioCaptureResult? first = await capture.StopAsync(ct);
        Assert.NotNull(first);
        Assert.True(first.HasDetectedSpeech);
        Assert.True(PcmSpeechCheck.HasAudibleSpeech(first.WavData.Span));

        // Reuse the same WasapiCapture instance for a second session immediately after StopAsync.
        FakeAudioClientSession secondClient = new(new AudioMixFormat(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 2));
        enumerator.CommunicationsEndpoint = new FakeAudioEndpoint("mic-comm-2", secondClient);
        enumerator.CommunicationsException = null;

        await capture.StartAsync(ct);
        Assert.True(capture.IsRecording);
        secondClient.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.5), 8_000);
        fakeTime.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(secondClient.CaptureClient.WaitUntilDrained());
        Assert.True(capture.RecordingDurationSeconds >= 0.4);

        AudioCaptureResult? second = await capture.StopAsync(ct);
        Assert.NotNull(second);
        Assert.True(second.HasDetectedSpeech);

        // Calling StartAsync while already recording cleanly cancels prior session and starts new one.
        FakeAudioClientSession thirdClient = new(new AudioMixFormat(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 4));
        FakeAudioClientSession fourthClient = new(new AudioMixFormat(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 4));
        enumerator.CommunicationsEndpoint = new FakeAudioEndpoint("mic-3", thirdClient);
        await capture.StartAsync(ct);

        // Push padded Int16 (BlockAlign = 4 for 1 ch 16-bit) and truncated packet (ignored cleanly).
        byte[] int16Padded = new byte[528 * 4];
        byte[] sine16 = FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.033);
        for (int f = 0; f < 528; f++)
        {
            sine16.AsSpan(f * 2, 2).CopyTo(int16Padded.AsSpan(f * 4, 2));
        }

        thirdClient.CaptureClient.EnqueuePacket([1, 2], 4); // truncated < frameCount * blockAlign
        thirdClient.CaptureClient.EnqueuePacket(int16Padded, 528);
        Assert.True(thirdClient.CaptureClient.WaitUntilDrained());

        enumerator.CommunicationsEndpoint = new FakeAudioEndpoint("mic-4", fourthClient);
        await capture.StartAsync(ct);
        Assert.True(thirdClient.IsStopped);
        Assert.True(thirdClient.IsDisposed);
        Assert.True(capture.IsRecording);
        capture.Cancel();
    }

    /// <summary>Verifies public constructors, Start() denial handling, unrelated notifications, and default Trace calibration output.</summary>
    [Fact(Timeout = 5000)]
    public async Task PublicConstructorsStartDenialDefaultTraceCalibrationAndUnrelatedNotifications()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Public constructors behave safely on any host without touching COM at construction time.
        using (WasapiCapture defaultCap = new())
        {
            Assert.False(defaultCap.IsRecording);
            Assert.Equal(new Uri("ms-settings:privacy-microphone"), defaultCap.PrivacySettingsUri);
            defaultCap.RefreshPermissionState();
            if (!OperatingSystem.IsWindows())
            {
                await Assert.ThrowsAsync<PlatformNotSupportedException>(() => defaultCap.StartAsync(ct));
            }
        }

        FakeTimeProvider fakeTime = new();
        using (WasapiCapture customTimeCap = new(fakeTime))
        {
            Assert.False(customTimeCap.IsRecording);
        }

        // Start() throwing E_ACCESSDENIED surfaces MicrophoneAccessDeniedException and sets PermissionState = Denied.
        FakeAudioClientSession startDeniedClient = new(new AudioMixFormat(AudioSampleFormat.IeeeFloat32, 48_000, 1, 32, 4))
        {
            StartException = FakeAudioEndpointEnumerator.CreateComException("Denied on Start", WasapiHResults.AccessDenied),
        };
        FakeAudioEndpointEnumerator startDeniedEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-start-denied", startDeniedClient) };
        FakeMicrophonePrivacyReader privacy = new() { NextState = MicrophonePermissionState.Granted };
        using (WasapiCapture startDeniedCap = new(startDeniedEnum, privacy, fakeTime))
        {
            await Assert.ThrowsAsync<MicrophoneAccessDeniedException>(() => startDeniedCap.StartAsync(ct));
            Assert.Equal(MicrophonePermissionState.Denied, startDeniedCap.PermissionState);
            Assert.False(startDeniedCap.IsRecording);
        }

        // Default Trace calibration sink ("true") + Multimedia/unrelated OnDeviceRemoved ignored.
        AudioMixFormat format = new(AudioSampleFormat.PcmInt16, 16_000, 1, 16, 2);
        FakeAudioClientSession traceClient = new(format);
        FakeAudioEndpointEnumerator traceEnum = new() { CommunicationsEndpoint = new FakeAudioEndpoint("mic-trace", traceClient) };
        using WasapiCapture traceCap = new(
            traceEnum,
            privacy,
            fakeTime,
            name => name == WasapiCapture.VadCalibrationEnvironmentVariable ? "true" : null,
            calibrationLogSink: null);

        int interrupted = 0;
        traceCap.Interrupted += (_, _) => interrupted++;
        await traceCap.StartAsync(ct);

        traceEnum.RaiseDefaultDeviceChanged(AudioEndpointFlow.Capture, AudioEndpointRole.Multimedia, "mic-other");
        traceEnum.RaiseDeviceRemoved("mic-other");
        Assert.Equal(0, interrupted);

        traceClient.CaptureClient.EnqueuePacket(FakeAudioSignalBuilder.BuildSineInt16(16_000, 1, 0.35), 5_600);
        fakeTime.Advance(TimeSpan.FromMilliseconds(350));
        Assert.True(traceClient.CaptureClient.WaitUntilDrained());
        AudioCaptureResult? res = await traceCap.StopAsync(ct);
        Assert.NotNull(res);
    }

    /// <summary>Records 2 seconds from the real Windows default microphone endpoint in an interactive desktop session.</summary>
    [Fact(Timeout = 15000)]
    [Trait("Category", "Interactive")]
    public async Task RecordsTwoSecondsFromDefaultWindowsMicrophone()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using WasapiCapture capture = new();
        Assert.Equal(new Uri("ms-settings:privacy-microphone"), capture.PrivacySettingsUri);

        MicrophonePermissionState permission = await capture.RequestPermissionAsync(ct);
        if (permission == MicrophonePermissionState.Denied)
        {
            MicrophoneAccessDeniedException denied = await Assert.ThrowsAsync<MicrophoneAccessDeniedException>(() => capture.StartAsync(ct));
            Assert.Equal(new Uri("ms-settings:privacy-microphone"), denied.SettingsUri);
            return;
        }

        await capture.StartAsync(ct);
        Assert.True(capture.IsRecording);

        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        AudioCaptureResult? result = await capture.StopAsync(ct);
        Assert.False(capture.IsRecording);
        Assert.NotNull(result);
        Assert.True(result.Duration >= 1.5);
        Assert.True(result.WavData.Length > AudioDefaults.MinimumCaptureBytes);
        Assert.NotNull(WavCodec.PcmDurationSeconds(result.WavData.Span));
    }
}
