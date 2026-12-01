using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Svaram.Audio;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Verifies WavCodec and PcmSpeechCheck against deterministic macOS-exported audio.json goldens.</summary>
public sealed class AudioGoldenTests
{
    /// <summary>Asserts every case in audio.json.gz matches macOS on speech detection, duration, chunk offsets, and padded SHA-256.</summary>
    [Fact]
    [Trait("Parity", "WindowsGoldenExportTests.buildAudioPayload")]
    public void AudioGoldensMatchMacOSExactly()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("audio.json.gz");
        JsonElement[] cases = doc.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.True(cases.Length >= 20, $"Expected at least 20 audio golden cases, found {cases.Length}.");

        foreach (JsonElement item in cases)
        {
            string id = item.GetProperty("id").GetString()!;
            byte[] wavBytes = SynthesizeWav(item.GetProperty("generator"));
            JsonElement expected = item.GetProperty("expected");

            bool expectedSpeech = expected.GetProperty("hasAudibleSpeech").GetBoolean();
            bool actualSpeech = PcmSpeechCheck.HasAudibleSpeech(wavBytes);
            Assert.True(expectedSpeech == actualSpeech, $"Case '{id}': hasAudibleSpeech expected {expectedSpeech}, got {actualSpeech}.");

            JsonElement expectedDurEl = expected.GetProperty("pcmDurationSeconds");
            double? actualDur = WavCodec.PcmDurationSeconds(wavBytes);
            if (expectedDurEl.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(actualDur);
            }
            else
            {
                Assert.NotNull(actualDur);
                Assert.True(
                    Math.Abs(expectedDurEl.GetDouble() - actualDur.Value) <= 1e-9,
                    $"Case '{id}': pcmDurationSeconds expected {expectedDurEl.GetDouble()}, got {actualDur.Value}.");
            }

            byte[] padded = WavCodec.AppendTrailingSilence(wavBytes, seconds: 0.25);
            int expectedPaddedLen = expected.GetProperty("appendTrailingSilenceLength").GetInt32();
            Assert.Equal(expectedPaddedLen, padded.Length);

            string expectedSha = expected.GetProperty("appendTrailingSilenceSha256").GetString()!;
            string actualSha = Convert.ToHexStringLower(SHA256.HashData(padded));
            Assert.True(
                string.Equals(expectedSha, actualSha, StringComparison.Ordinal),
                $"Case '{id}': appendTrailingSilence SHA-256 mismatch. Expected {expectedSha}, got {actualSha}.");

            JsonElement expectedChunkEl = expected.GetProperty("findDataChunk");
            WavChunkInfo? actualChunk = WavCodec.FindDataChunk(wavBytes);
            if (expectedChunkEl.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(actualChunk);
            }
            else
            {
                Assert.NotNull(actualChunk);
                Assert.Equal(expectedChunkEl.GetProperty("sizeOffset").GetInt32(), actualChunk.Value.SizeOffset);
                Assert.Equal(expectedChunkEl.GetProperty("payloadOffset").GetInt32(), actualChunk.Value.PayloadOffset);
                Assert.Equal(expectedChunkEl.GetProperty("payloadSize").GetInt64(), actualChunk.Value.PayloadSize);
            }
        }
    }

    private static byte[] SynthesizeWav(JsonElement spec)
    {
        JsonElement rawHexEl = spec.GetProperty("rawHex");
        if (rawHexEl.ValueKind == JsonValueKind.String)
        {
            return Convert.FromHexString(rawHexEl.GetString()!);
        }

        uint sampleRateHz = spec.GetProperty("sampleRateHz").GetUInt32();
        ushort channels = spec.GetProperty("channels").GetUInt16();

        List<short> samples = [];
        foreach (JsonElement seg in spec.GetProperty("segments").EnumerateArray())
        {
            string kind = seg.GetProperty("kind").GetString()!;
            int count = seg.GetProperty("count").GetInt32();
            switch (kind)
            {
                case "constant":
                {
                    short val = (short)(seg.GetProperty("value").ValueKind == JsonValueKind.Null ? 0 : seg.GetProperty("value").GetInt32());
                    for (int i = 0; i < count; i++)
                    {
                        samples.Add(val);
                    }

                    break;
                }
                case "moduloNoise":
                {
                    int period = seg.GetProperty("period").GetInt32();
                    int offset = seg.GetProperty("offset").GetInt32();
                    int step = seg.GetProperty("step").GetInt32();
                    for (int i = 0; i < count; i++)
                    {
                        samples.Add((short)(((i * step) % period) - offset));
                    }

                    break;
                }
                case "sine":
                {
                    double amp = seg.GetProperty("amplitude").GetDouble();
                    double freq = seg.GetProperty("frequencyHz").GetDouble();
                    double sr = seg.GetProperty("sampleRateHz").ValueKind == JsonValueKind.Null
                        ? sampleRateHz
                        : seg.GetProperty("sampleRateHz").GetDouble();
                    for (int i = 0; i < count; i++)
                    {
                        samples.Add(DeterministicSineSample(i, amp, freq, sr));
                    }

                    break;
                }
                case "impulse":
                {
                    int period = Math.Max(1, seg.GetProperty("period").GetInt32());
                    short val = (short)seg.GetProperty("value").GetInt32();
                    for (int i = 0; i < count; i++)
                    {
                        samples.Add((i % period) == 0 ? val : (short)0);
                    }

                    break;
                }
                default:
                    throw new InvalidOperationException($"Unknown segment kind '{kind}'.");
            }
        }

        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);

        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16u);
        writer.Write((ushort)1);
        writer.Write(channels);
        writer.Write(sampleRateHz);
        uint computedByteRate = sampleRateHz * channels * 2u;
        JsonElement byteRateEl = spec.GetProperty("byteRateOverride");
        uint byteRate = byteRateEl.ValueKind == JsonValueKind.Null ? computedByteRate : byteRateEl.GetUInt32();
        writer.Write(byteRate);
        writer.Write((ushort)(channels * 2));
        writer.Write((ushort)16);

        void AppendChunks(JsonElement chunks)
        {
            foreach (JsonElement chunk in chunks.EnumerateArray())
            {
                string fourCC = chunk.GetProperty("fourCC").GetString()!;
                byte[] payload = Convert.FromHexString(chunk.GetProperty("payloadHex").GetString()!);
                writer.Write(Encoding.ASCII.GetBytes(fourCC));
                writer.Write((uint)payload.Length);
                writer.Write(payload);
                if ((payload.Length & 1) != 0)
                {
                    writer.Write((byte)0);
                }
            }
        }

        AppendChunks(spec.GetProperty("extraChunksBeforeData"));

        if (!spec.GetProperty("omitDataChunk").GetBoolean())
        {
            int pcmBytes = samples.Count * 2;
            JsonElement declaredOverrideEl = spec.GetProperty("declaredDataSizeOverride");
            uint dataSize = declaredOverrideEl.ValueKind == JsonValueKind.Null
                ? (uint)pcmBytes
                : declaredOverrideEl.GetUInt32();
            writer.Write("data"u8);
            writer.Write(dataSize);
            foreach (short sample in samples)
            {
                writer.Write(sample);
            }

            if ((pcmBytes & 1) != 0)
            {
                writer.Write((byte)0);
            }
        }

        AppendChunks(spec.GetProperty("extraChunksAfterData"));

        JsonElement trailingEl = spec.GetProperty("trailingRawHex");
        if (trailingEl.ValueKind == JsonValueKind.String)
        {
            writer.Write(Convert.FromHexString(trailingEl.GetString()!));
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);

        JsonElement truncateEl = spec.GetProperty("truncateToBytes");
        if (truncateEl.ValueKind != JsonValueKind.Null)
        {
            int limit = truncateEl.GetInt32();
            if (limit < wav.Length)
            {
                return wav[..limit];
            }
        }

        return wav;
    }

    private static short DeterministicSineSample(int index, double amplitude, double frequencyHz, double sampleRateHz)
    {
        double cycles = (index * frequencyHz) / sampleRateHz;
        long whole = (long)cycles;
        double frac = cycles - whole;
        double sign;
        double u;
        if (frac >= 0.5)
        {
            sign = -1.0;
            u = frac - 0.5;
        }
        else
        {
            sign = 1.0;
            u = frac;
        }

        if (u > 0.25)
        {
            u = 0.5 - u;
        }

        double theta = u * (2.0 * Math.PI);
        double x2 = theta * theta;
        double term = theta;
        double sum = theta;
        for (int k = 1; k <= 10; k++)
        {
            term = -term * x2 / ((2 * k) * (2 * k + 1));
            sum += term;
        }

        double value = amplitude * sign * sum;
        double clamped = Math.Clamp(value, -32768.0, 32767.0);
        return (short)clamped;
    }
}
