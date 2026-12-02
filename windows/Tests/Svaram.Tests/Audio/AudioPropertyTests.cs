using FsCheck;
using FsCheck.Xunit;
using Svaram.Audio;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Property tests verifying WavCodec, PcmSpeechCheck, MeterMath, and SpeechDetector never throw and satisfy invariants.</summary>
public sealed class AudioPropertyTests
{
    /// <summary>Verifies WavCodec and PcmSpeechCheck never throw on arbitrary byte arrays and produce deterministic results.</summary>
    [Property(MaxTest = 1000)]
    public void WavCodecAndPcmSpeechNeverThrowAndAreDeterministicOnRandomBytes(byte[]? rawBytes, byte tagSelector)
    {
        byte[] data = rawBytes ?? [];
        string fourCC = (tagSelector % 4) switch
        {
            0 => "data",
            1 => "fmt ",
            2 => "LIST",
            _ => "JUNK",
        };

        WavChunkInfo? c1 = WavCodec.FindChunk(fourCC, data);
        WavChunkInfo? c2 = WavCodec.FindChunk(fourCC, data);
        Assert.Equal(c1, c2);

        WavChunkInfo? d1 = WavCodec.FindDataChunk(data);
        WavChunkInfo? d2 = WavCodec.FindDataChunk(data);
        Assert.Equal(d1, d2);

        double? dur1 = WavCodec.PcmDurationSeconds(data);
        double? dur2 = WavCodec.PcmDurationSeconds(data);
        Assert.Equal(dur1, dur2);
        if (dur1.HasValue)
        {
            Assert.True(double.IsFinite(dur1.Value) && dur1.Value >= 0.0);
        }

        bool speech1 = PcmSpeechCheck.HasAudibleSpeech(data);
        bool speech2 = PcmSpeechCheck.HasAudibleSpeech(data);
        Assert.Equal(speech1, speech2);

        byte[] padded1 = WavCodec.AppendTrailingSilence(data, 0.25);
        byte[] padded2 = WavCodec.AppendTrailingSilence(data, 0.25);
        Assert.Equal(padded1, padded2);
        if (data.Length >= AudioDefaults.WavHeaderBytes)
        {
            Assert.Equal(data.Length + 8000, padded1.Length);
        }
        else
        {
            Assert.Equal(data, padded1);
        }
    }

    /// <summary>Verifies BuildWav duration equals samples / 16000 and chunk sizes match sample count.</summary>
    [Property(MaxTest = 1000)]
    public void BuiltWavDurationEqualsSampleCountDividedBy16000(short[]? rawSamples)
    {
        short[] samples = rawSamples ?? [];
        byte[] wav = WavCodec.BuildWav(samples);

        Assert.Equal(44 + samples.Length * 2, wav.Length);

        WavChunkInfo? dataChunk = WavCodec.FindDataChunk(wav);
        Assert.NotNull(dataChunk);
        Assert.Equal(44, dataChunk.Value.PayloadOffset);
        Assert.Equal(samples.Length * 2L, dataChunk.Value.PayloadSize);

        double? duration = WavCodec.PcmDurationSeconds(wav);
        Assert.NotNull(duration);
        Assert.Equal(samples.Length / 16_000.0, duration.Value, precision: 12);
    }

    /// <summary>Verifies MeterMath bounds [-160, 0] dBFS and [0.10, 1.0] curve monotonicity across arbitrary frames.</summary>
    [Property(MaxTest = 1000)]
    public void MeterMathOutputsStayBoundedAndCurveIsMonotonic(short[]? rawSamples, NormalFloat f1, NormalFloat f2)
    {
        short[] samples = rawSamples ?? [];
        (float avgDb, float peakDb) = MeterMath.MeasureFrameDbfs(samples);
        Assert.InRange(avgDb, -160.0f, 0.0f);
        Assert.InRange(peakDb, -160.0f, 0.0f);
        if (samples.Length > 0)
        {
            Assert.True(peakDb >= avgDb - 1e-4f);
        }

        double d1 = Math.Clamp(f1.Get, -200.0, 20.0);
        double d2 = Math.Clamp(f2.Get, -200.0, 20.0);
        double c1 = MeterMath.CurveLevel(d1);
        double c2 = MeterMath.CurveLevel(d2);
        Assert.InRange(c1, 0.10, 1.0);
        Assert.InRange(c2, 0.10, 1.0);
        if (d1 <= d2)
        {
            Assert.True(c1 <= c2);
        }
    }

    /// <summary>Verifies OpusOggEncoder never throws on random bytes, is deterministic, and any valid WAV encodes to valid Ogg Opus.</summary>
    [Property(MaxTest = 1000)]
    public void OpusOggEncoderNeverThrowsAndProducesDeterministicValidOggOpus(byte[]? rawBytes, short[]? rawSamples)
    {
        OpusOggEncoder encoder = new();
        byte[] arbitrary = rawBytes ?? [];
        EncodedAudio? a1 = encoder.Encode(arbitrary);
        EncodedAudio? a2 = encoder.Encode(arbitrary);
        Assert.Equal(a1, a2);
        if (a1 is not null)
        {
            Assert.Equal(AudioDefaults.OpusOggMimeType, a1.MimeType);
            OggOpusTestValidator.Validate(a1.Bytes.ToArray());
        }

        short[] samples = rawSamples is { Length: > 0 } ? rawSamples : [0];
        if (samples.Length > 1600)
        {
            samples = samples[..1600];
        }

        byte[] validWav = WavCodec.BuildWav(samples);
        EncodedAudio? validEncoded = encoder.Encode(validWav);
        Assert.NotNull(validEncoded);
        Assert.Equal(AudioDefaults.OpusOggMimeType, validEncoded.MimeType);
        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(validEncoded.Bytes.ToArray());
        Assert.Equal(samples.Length * 3L, parsed.FinalGranule - parsed.PreSkip48k);
    }
}
