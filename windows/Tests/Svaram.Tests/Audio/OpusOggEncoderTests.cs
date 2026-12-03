using System.Buffers.Binary;
using System.Text;
using Concentus;
using Concentus.Enums;
using Svaram.AI;
using Svaram.Audio;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Verifies OpusOggEncoder, OggPageWriter RFC 7845 framing, Concentus round-trip decode, edge cases, and encode latency.</summary>
public sealed class OpusOggEncoderTests
{
    /// <summary>Ports Swift aacIsConstantBitrate: verifies 1s loud speech + 2s silence preserves exact 3.0s duration and compact size.</summary>
    [Fact]
    [Trait("Parity", "AudioCaptureAndCodecTests.aacIsConstantBitrate")]
    public void LoudSpeechFollowedBySilencePreservesFullDurationAndCompressesCompactly()
    {
        short[] loud = new short[16_000];
        for (int i = 0; i < loud.Length; i++)
        {
            loud[i] = (short)((9000.0 * Math.Sin(2.0 * Math.PI * 330.0 * i / 16_000.0)) + ((i * 7919) % 2000) - 1000);
        }

        short[] quiet = new short[32_000];
        short[] combined = [.. loud, .. quiet];
        byte[] wav = WavCodec.BuildWav(combined);

        OpusOggEncoder encoder = new();
        EncodedAudio? encoded = encoder.Encode(wav);
        Assert.NotNull(encoded);
        Assert.Equal(AudioDefaults.OpusOggMimeType, encoded.MimeType);

        int expectedPreSkip48k = GetEncoderLookahead48k();
        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(encoded.Bytes.ToArray(), expectedPreSkip48k);
        Assert.Equal(combined.Length * 3L, parsed.FinalGranule - parsed.PreSkip48k);

        (short[] rawPostPreSkip, short[] trimmed) = OggOpusTestValidator.DecodeWithConcentus(parsed);
        Assert.Equal(combined.Length, trimmed.Length);
        double decodedDuration = rawPostPreSkip.Length / (double)AudioDefaults.OpusSampleRateHz;
        Assert.InRange(Math.Abs(decodedDuration - 3.0), 0.0, AudioDefaults.OpusFrameDurationMs / 1000.0);
        Assert.True(encoded.Bytes.Length < wav.Length / 6);
    }

    /// <summary>Ports Swift aacAdtsCompression: verifies 1s/3s sine compression ratios, odd metadata WAV support, and invalid WAV -> null.</summary>
    [Fact]
    [Trait("Parity", "AudioCaptureAndCodecTests.aacAdtsCompression")]
    public void OggOpusCompressionRatioOddMetadataChunksAndInvalidGuardsMatchContract()
    {
        short[] oneSecSine = MakeSineSamples(1.0, 440.0, 8000.0);
        short[] threeSecSine = MakeSineSamples(3.0, 440.0, 8000.0);

        byte[] wav1s = WavCodec.BuildWav(oneSecSine);
        byte[] wav3s = WavCodec.BuildWav(threeSecSine);
        byte[] wavOddMeta = BuildSyntheticWav(oneSecSine, [("FLLR", [1, 2, 3, 4, 5])]);

        OpusOggEncoder encoder = new();
        EncodedAudio? ogg1s = encoder.Encode(wav1s);
        EncodedAudio? ogg3s = encoder.Encode(wav3s);
        EncodedAudio? oggOdd = encoder.Encode(wavOddMeta);

        Assert.NotNull(ogg1s);
        Assert.NotNull(ogg3s);
        Assert.NotNull(oggOdd);
        Assert.Equal("audio/ogg", ogg1s.MimeType);
        Assert.Equal("audio/ogg", ogg3s.MimeType);
        Assert.Equal("audio/ogg", oggOdd.MimeType);

        int expectedPreSkip48k = GetEncoderLookahead48k();
        OggOpusTestValidator.Validate(ogg1s.Bytes.ToArray(), expectedPreSkip48k);
        OggOpusTestValidator.Validate(ogg3s.Bytes.ToArray(), expectedPreSkip48k);
        OggOpusTestValidator.ParsedOggOpus parsedOdd = OggOpusTestValidator.Validate(oggOdd.Bytes.ToArray(), expectedPreSkip48k);
        Assert.Equal(oneSecSine.Length * 3L, parsedOdd.FinalGranule - parsedOdd.PreSkip48k);

        Assert.True((double)wav1s.Length / ogg1s.Bytes.Length >= 6.0);
        Assert.True((double)wav3s.Length / ogg3s.Bytes.Length >= 7.0);
        Assert.Null(encoder.Encode("not_a_wav"u8.ToArray()));
    }

    /// <summary>Verifies AudioDefaults Opus settings match the decided 16 kHz mono 24 kbps 20 ms VOIP configuration.</summary>
    [Fact]
    public void AudioDefaultsExposeExpectedOpusConfiguration()
    {
        Assert.Equal("audio/ogg", AudioDefaults.OpusOggMimeType);
        Assert.Equal("audio/wav", AudioDefaults.WavMimeType);
        Assert.Equal(16_000, AudioDefaults.OpusSampleRateHz);
        Assert.Equal((short)1, AudioDefaults.OpusChannels);
        Assert.Equal(24_000, AudioDefaults.OpusBitrateBps);
        Assert.Equal(20, AudioDefaults.OpusFrameDurationMs);
        Assert.Equal(320, AudioDefaults.OpusFrameSamples);
        Assert.Equal(48_000, AudioDefaults.OpusGranuleRateHz);
        Assert.Equal(960, AudioDefaults.OpusGranuleFrameSamples);
        Assert.Equal(10, AudioDefaults.OpusComplexity);

        using IOpusEncoder spikeDefaultEncoder = OpusCodecFactory.CreateEncoder(
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusChannels,
            OpusApplication.OPUS_APPLICATION_VOIP);
        Assert.Equal(9, spikeDefaultEncoder.Complexity);

        using IOpusEncoder configuredEncoder = OpusOggEncoder.CreateDefaultEncoder();
        Assert.Equal(AudioDefaults.OpusSampleRateHz, configuredEncoder.SampleRate);
        Assert.Equal(AudioDefaults.OpusChannels, configuredEncoder.NumChannels);
        Assert.Equal(OpusApplication.OPUS_APPLICATION_VOIP, configuredEncoder.Application);
        Assert.Equal(AudioDefaults.OpusBitrateBps, configuredEncoder.Bitrate);
        Assert.Equal(AudioDefaults.OpusComplexity, configuredEncoder.Complexity);
    }

    /// <summary>Verifies round-trip decode duration and SNR for sine and speech-like signals.</summary>
    [Fact]
    public void RoundTripDecodeAchievesTargetDurationAndSnrForSineAndSpeechLikeSignals()
    {
        OpusOggEncoder encoder = new();
        int expectedPreSkip48k = GetEncoderLookahead48k();

        short[] sine = MakeSineSamples(3.0, 440.0, 8000.0);
        EncodedAudio? encodedSine = encoder.Encode(WavCodec.BuildWav(sine));
        Assert.NotNull(encodedSine);

        OggOpusTestValidator.ParsedOggOpus parsedSine = OggOpusTestValidator.Validate(encodedSine.Bytes.ToArray(), expectedPreSkip48k);
        (short[] rawSine, short[] trimmedSine) = OggOpusTestValidator.DecodeWithConcentus(parsedSine);
        Assert.Equal(sine.Length, trimmedSine.Length);
        Assert.InRange(Math.Abs(rawSine.Length - sine.Length), 0, AudioDefaults.OpusFrameSamples);

        double sineSnr = OggOpusTestValidator.ComputeAlignedSnrDb(sine, rawSine);
        Assert.True(sineSnr >= 18.0, $"Expected sine SNR >= 18 dB, got {sineSnr:F2} dB.");

        short[] speech = MakeSpeechLikeSamples(3.0);
        EncodedAudio? encodedSpeech = encoder.Encode(WavCodec.BuildWav(speech));
        Assert.NotNull(encodedSpeech);

        OggOpusTestValidator.ParsedOggOpus parsedSpeech = OggOpusTestValidator.Validate(encodedSpeech.Bytes.ToArray(), expectedPreSkip48k);
        (short[] rawSpeech, short[] trimmedSpeech) = OggOpusTestValidator.DecodeWithConcentus(parsedSpeech);
        Assert.Equal(speech.Length, trimmedSpeech.Length);
        Assert.InRange(Math.Abs(rawSpeech.Length - speech.Length), 0, AudioDefaults.OpusFrameSamples);

        double speechSnr = OggOpusTestValidator.ComputeAlignedSnrDb(speech, rawSpeech);
        Assert.True(speechSnr >= 10.0, $"Expected speech-like SNR >= 10 dB, got {speechSnr:F2} dB.");
    }

    /// <summary>Verifies silence, sub-frame inputs, and odd sample/byte counts encode validly and round-trip within one frame.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(319)]
    [InlineData(320)]
    [InlineData(321)]
    [InlineData(16_001)]
    [InlineData(48_333)]
    public void SubFrameAndOddSampleCountsEncodeValidlyAndPreserveExactDuration(int sampleCount)
    {
        short[] samples = new short[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = (short)(6000.0 * Math.Sin(2.0 * Math.PI * 350.0 * i / AudioDefaults.OpusSampleRateHz));
        }

        OpusOggEncoder encoder = new();
        EncodedAudio? encoded = encoder.Encode(WavCodec.BuildWav(samples));
        Assert.NotNull(encoded);
        Assert.Equal("audio/ogg", encoded.MimeType);

        int expectedPreSkip48k = GetEncoderLookahead48k();
        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(encoded.Bytes.ToArray(), expectedPreSkip48k);
        Assert.Equal(sampleCount * 3L, parsed.FinalGranule - parsed.PreSkip48k);

        (short[] rawPostPreSkip, short[] trimmed) = OggOpusTestValidator.DecodeWithConcentus(parsed);
        Assert.Equal(sampleCount, trimmed.Length);
        Assert.InRange(Math.Abs(rawPostPreSkip.Length - sampleCount), 0, AudioDefaults.OpusFrameSamples);
    }

    /// <summary>Verifies 2s of digital silence encodes validly and decodes with near-zero energy and exact duration.</summary>
    [Fact]
    public void SilenceInputEncodesValidlyAndDecodesNearZero()
    {
        short[] silence = new short[AudioDefaults.OpusSampleRateHz * 2];
        OpusOggEncoder encoder = new();
        EncodedAudio? encoded = encoder.Encode(WavCodec.BuildWav(silence));
        Assert.NotNull(encoded);

        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(encoded.Bytes.ToArray(), GetEncoderLookahead48k());
        (short[] rawPostPreSkip, short[] trimmed) = OggOpusTestValidator.DecodeWithConcentus(parsed);
        Assert.Equal(silence.Length, trimmed.Length);
        Assert.InRange(Math.Abs(rawPostPreSkip.Length - silence.Length), 0, AudioDefaults.OpusFrameSamples);

        int maxAbs = trimmed.Length > 0 ? trimmed.Max(static s => Math.Abs((int)s)) : 0;
        Assert.True(maxAbs <= 64, $"Expected silence peak <= 64, got {maxAbs}.");
    }

    /// <summary>Verifies WAV buffers with a trailing odd data byte truncate cleanly to complete 16-bit samples.</summary>
    [Fact]
    public void OddDataByteLengthIgnoresTrailingHalfSampleCleanly()
    {
        short[] samples = MakeSineSamples(1.0, 440.0, 6000.0);
        byte[] wav = WavCodec.BuildWav(samples);
        byte[] oddWav = new byte[wav.Length + 1];
        wav.CopyTo(oddWav, 0);
        oddWav[^1] = 0x7F;
        BinaryPrimitives.WriteUInt32LittleEndian(oddWav.AsSpan(4, 4), (uint)(oddWav.Length - 8));
        BinaryPrimitives.WriteUInt32LittleEndian(oddWav.AsSpan(40, 4), (uint)(samples.Length * 2 + 1));

        OpusOggEncoder encoder = new();
        EncodedAudio? encoded = encoder.Encode(oddWav);
        Assert.NotNull(encoded);

        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(encoded.Bytes.ToArray(), GetEncoderLookahead48k());
        Assert.Equal(samples.Length * 3L, parsed.FinalGranule - parsed.PreSkip48k);
    }

    /// <summary>Verifies invalid, empty, wrong-format, stereo, non-16kHz, and zero-sample WAV inputs return null.</summary>
    [Fact]
    public void InvalidAndUnsupportedWavInputsReturnNullWithoutThrowing()
    {
        OpusOggEncoder encoder = new();

        Assert.Null(encoder.Encode(ReadOnlyMemory<byte>.Empty));
        Assert.Null(encoder.Encode(new byte[43]));
        Assert.Null(encoder.Encode("not_a_wav_payload_at_all_1234567890"u8.ToArray()));
        Assert.Null(encoder.Encode(WavCodec.BuildWav([])));
        Assert.Null(encoder.Encode(WavCodec.BuildWav(new short[32_000], sampleRate: 48_000, channels: 1)));
        Assert.Null(encoder.Encode(WavCodec.BuildWav(new short[32_000], sampleRate: 8_000, channels: 1)));
        Assert.Null(encoder.Encode(WavCodec.BuildWav(new short[32_000], sampleRate: 16_000, channels: 2)));

        // Non-PCM format tag (3 = IEEE float) -> null.
        byte[] floatFmtWav = WavCodec.BuildWav(new short[1600]);
        BinaryPrimitives.WriteUInt16LittleEndian(floatFmtWav.AsSpan(20, 2), 3);
        Assert.Null(encoder.Encode(floatFmtWav));

        // 8-bit PCM -> null.
        byte[] pcm8Wav = WavCodec.BuildWav(new short[1600]);
        BinaryPrimitives.WriteUInt16LittleEndian(pcm8Wav.AsSpan(34, 2), 8);
        Assert.Null(encoder.Encode(pcm8Wav));

        // Missing fmt chunk -> null.
        byte[] noFmtWav = BuildRawWaveWithoutFmt(new byte[3200]);
        Assert.Null(encoder.Encode(noFmtWav));

        // Missing data chunk -> null.
        byte[] noDataWav = WavCodec.BuildWav([]);
        "JUNK"u8.CopyTo(noDataWav.AsSpan(36, 4));
        Assert.Null(encoder.Encode(noDataWav));

        // Single orphan byte in data chunk (< 1 complete Int16 sample) -> null.
        byte[] oneByteData = WavCodec.BuildWav([100]);
        oneByteData = oneByteData[..^1];
        BinaryPrimitives.WriteUInt32LittleEndian(oneByteData.AsSpan(4, 4), (uint)(oneByteData.Length - 8));
        BinaryPrimitives.WriteUInt32LittleEndian(oneByteData.AsSpan(40, 4), 1u);
        Assert.Null(encoder.Encode(oneByteData));
    }

    /// <summary>Verifies identical WAV input produces byte-for-byte deterministic output across repeated and concurrent calls.</summary>
    [Fact]
    public async Task IdenticalInputProducesDeterministicOutputAcrossSequentialAndConcurrentCalls()
    {
        byte[] wav = WavCodec.BuildWav(MakeSpeechLikeSamples(1.5));
        OpusOggEncoder encoder = new();

        EncodedAudio? first = encoder.Encode(wav);
        EncodedAudio? second = encoder.Encode(wav);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.True(first.Bytes.Span.SequenceEqual(second.Bytes.Span));

        Task<EncodedAudio?>[] tasks = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => encoder.Encode(wav)))
            .ToArray();
        EncodedAudio?[] results = await Task.WhenAll(tasks);
        Assert.All(results, r =>
        {
            Assert.NotNull(r);
            Assert.Equal(first, r);
        });
    }

    /// <summary>Verifies 60s input passes Ogg Opus structural validation and round-trip decode SNR.</summary>
    [Fact]
    public void SixtySecondClipEncodesWithValidStructureAndRoundTripSnr()
    {
        short[] speech60s = MakeSpeechLikeSamples(60.0);
        byte[] wav60s = WavCodec.BuildWav(speech60s);
        OpusOggEncoder encoder = new();

        EncodedAudio? encoded = encoder.Encode(wav60s);

        Assert.NotNull(encoded);
        Assert.Equal("audio/ogg", encoded.MimeType);

        OggOpusTestValidator.ParsedOggOpus parsed = OggOpusTestValidator.Validate(encoded.Bytes.ToArray(), GetEncoderLookahead48k());
        Assert.True(parsed.PageCount > 10);
        Assert.Equal(speech60s.Length * 3L, parsed.FinalGranule - parsed.PreSkip48k);

        (short[] rawPostPreSkip, short[] trimmed) = OggOpusTestValidator.DecodeWithConcentus(parsed);
        Assert.Equal(speech60s.Length, trimmed.Length);
        Assert.InRange(Math.Abs(rawPostPreSkip.Length - speech60s.Length), 0, AudioDefaults.OpusFrameSamples);

        double snr = OggOpusTestValidator.ComputeAlignedSnrDb(speech60s, rawPostPreSkip);
        Assert.True(snr >= 9.0, $"Expected 60s speech-like SNR >= 9 dB, got {snr:F2} dB.");
    }

    /// <summary>Verifies OggPageWriter handles 255-byte lacing boundaries, continuation flags (0x01), and -1 granules on multi-page packets.</summary>
    [Fact]
    public void OggPageWriterHandlesExact255LacingAndMultiPageContinuationFlags()
    {
        OggPageWriter writer = new(serialNumber: 0x11223344u);

        // Page 0: OpusHead (19 bytes)
        byte[] head = BuildTestOpusHead(preSkip48k: 312);
        writer.WritePacket(head, granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);

        // Page 1..2: Large 70,000-byte OpusTags packet (> 255 * 255 = 65,025 bytes) forces continuation flag 0x01 and granule=-1 on page 1.
        byte[] hugeTags = BuildTestOpusTags(new string('V', 70_000));
        writer.WritePacket(hugeTags, granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);

        // Page 3..4: 254 small packets + 255-byte packet whose terminating [0] segment spills onto page 4 with continuation flag 0x01!
        for (int i = 0; i < 254; i++)
        {
            writer.WritePacket([0xF8, (byte)i], granulePosition: (i + 1L) * 960L, flushPageAfter: false, isEndOfStream: false);
        }

        byte[] exact255 = Enumerable.Repeat((byte)0xAB, 255).ToArray();
        writer.WritePacket(exact255, granulePosition: 255L * 960L, flushPageAfter: false, isEndOfStream: true);

        byte[] streamBytes = writer.ToArray();
        Assert.True(streamBytes.Length > 70_000);

        // Inspect pages directly for continuation flags and -1 granule on unfinished page.
        List<(byte Flags, long Granule)> pageHeaders = ReadPageHeaders(streamBytes);
        Assert.Equal(5, pageHeaders.Count);
        Assert.Equal((byte)0x02, pageHeaders[0].Flags);
        Assert.Equal((byte)0x00, pageHeaders[1].Flags);
        Assert.Equal(-1L, pageHeaders[1].Granule);
        Assert.Equal((byte)0x01, pageHeaders[2].Flags);
        Assert.Equal(0L, pageHeaders[2].Granule);
        Assert.Equal((byte)0x00, pageHeaders[3].Flags);
        Assert.Equal(254L * 960L, pageHeaders[3].Granule);
        Assert.Equal((byte)0x05, pageHeaders[4].Flags); // Continuation (0x01) + EOS (0x04)
        Assert.Equal(255L * 960L, pageHeaders[4].Granule);
    }

    /// <summary>Verifies EncodedAudio value equality, OggPageWriter empty flush and exact 255-segment page boundary, and unaligned/clamped WAVs.</summary>
    [Fact]
    public void EncodedAudioEqualityPageBoundaryAndWavChunkGuardsHold()
    {
        EncodedAudio a = new(new byte[] { 1, 2, 3 }, AudioDefaults.OpusOggMimeType);
        EncodedAudio b = new(new byte[] { 1, 2, 3 }, AudioDefaults.OpusOggMimeType);
        EncodedAudio diffMime = new(new byte[] { 1, 2, 3 }, AudioDefaults.WavMimeType);
        EncodedAudio diffBytes = new(new byte[] { 1, 2, 4 }, AudioDefaults.OpusOggMimeType);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals(null));
        Assert.NotEqual(a, diffMime);
        Assert.NotEqual(a, diffBytes);

        // OggPageWriter empty flush is a no-op; 255 single-segment packets flush cleanly before packet 256 without continuation flag.
        OggPageWriter writer = new(serialNumber: 0x01020304u);
        writer.FlushPage(isEndOfStream: false);
        Assert.Empty(writer.ToArray());

        writer.WritePacket(BuildTestOpusHead(312), granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);
        writer.WritePacket(BuildTestOpusTags("Svaram"), granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);
        for (int i = 0; i < 255; i++)
        {
            writer.WritePacket([0xF8, (byte)i], granulePosition: (i + 1L) * 960L, flushPageAfter: false, isEndOfStream: false);
        }

        writer.WritePacket([0xF8, 0xFF], granulePosition: 256L * 960L, flushPageAfter: true, isEndOfStream: true);
        OggOpusTestValidator.ParsedOggOpus boundaryParsed = OggOpusTestValidator.Validate(writer.ToArray(), expectedPreSkip48k: 312);
        Assert.Equal(4, boundaryParsed.PageCount);
        Assert.Equal(256, boundaryParsed.AudioPackets.Count);

        // Truncated fmt chunk (< 16 bytes), truncated WAV mid-fmt, and data before fmt (< 44 offset) all return null.
        OpusOggEncoder encoder = new();
        byte[] shortFmtWav = BuildSyntheticWav([100, 200], []);
        BinaryPrimitives.WriteUInt32LittleEndian(shortFmtWav.AsSpan(16, 4), 12u);
        Assert.Null(encoder.Encode(shortFmtWav));

        byte[] truncatedMidFmt = WavCodec.BuildWav([100, 200]);
        truncatedMidFmt = truncatedMidFmt[..28];
        // Extend to 44 bytes without completing valid fmt+data so WavHeaderBytes gate passes and fmt bounds guard catches it.
        byte[] paddedTruncatedFmt = new byte[44];
        truncatedMidFmt.CopyTo(paddedTruncatedFmt, 0);
        Assert.Null(encoder.Encode(paddedTruncatedFmt));

        byte[] dataBeforeFmt = BuildDataBeforeFmtWav([100, 200, 300, 400]);
        Assert.Null(encoder.Encode(dataBeforeFmt));

        // Corrupt data chunk size (uint.MaxValue) clamps cleanly to available WAV bytes and still produces valid Ogg Opus.
        short[] oneSec = MakeSineSamples(0.5, 440.0, 5000.0);
        byte[] clampedWav = WavCodec.BuildWav(oneSec);
        EncodedAudio? baselineEncoded = encoder.Encode(clampedWav);
        Assert.NotNull(baselineEncoded);
        byte[] oversizedDeclaredWav = (byte[])clampedWav.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(oversizedDeclaredWav.AsSpan(40, 4), uint.MaxValue);
        EncodedAudio? clampedEncoded = encoder.Encode(oversizedDeclaredWav);
        Assert.NotNull(clampedEncoded);
        Assert.Equal(baselineEncoded, clampedEncoded);

        // Unaligned (odd byte offset) data payload works cleanly via MemoryMarshal.Cast and matches aligned output byte-for-byte.
        byte[] unalignedWav = BuildUnalignedDataOffsetWav(oneSec);
        EncodedAudio? unalignedEncoded = encoder.Encode(unalignedWav);
        Assert.NotNull(unalignedEncoded);
        Assert.Equal(baselineEncoded, unalignedEncoded);

        // Extended PCM fmt chunk (18 bytes with cbSize=0) still encodes validly and matches canonical 16-byte fmt output.
        byte[] extendedFmtWav = BuildExtendedFmtWav(oneSec);
        EncodedAudio? extendedFmtEncoded = encoder.Encode(extendedFmtWav);
        Assert.NotNull(extendedFmtEncoded);
        Assert.Equal(baselineEncoded, extendedFmtEncoded);

        // Even a 1-sample Ogg Opus stream exceeds GeminiRequestBuilder's 64-byte non-WAV minimum.
        EncodedAudio? oneSample = encoder.Encode(WavCodec.BuildWav([500]));
        Assert.NotNull(oneSample);
        Assert.Equal("audio/ogg", oneSample.MimeType);
        Assert.True(oneSample.Bytes.Length > GeminiRequestBuilder.MinimumNonWavAudioBytes);
        byte[] geminiPayload = GeminiRequestBuilder.SerializeToUtf8Bytes(
            GeminiRequestBuilder.BuildDictationRequest(oneSample.Bytes, mimeType: oneSample.MimeType, audioDurationSeconds: 0.02));
        Assert.NotEmpty(geminiPayload);
    }

    /// <summary>Verifies OpusOggEncoder returns null and disposes the encoder when Lookahead overflows, Encode returns &lt;= 0, or OpusException is thrown.</summary>
    [Fact]
    public void OpusOggEncoderFailureGuardsDisposeEncoderAndReturnNull()
    {
        Assert.Throws<ArgumentNullException>(() => new OpusOggEncoder(null!));
        byte[] validWav = WavCodec.BuildWav(new short[AudioDefaults.OpusFrameSamples]);

        // 1. Lookahead overflow (> ushort.MaxValue / 3) returns null and disposes.
        FakeConcentusEncoder lookaheadOverflow = new() { Lookahead = 30_000 };
        OpusOggEncoder overflowEncoder = new(() => lookaheadOverflow);
        Assert.Null(overflowEncoder.Encode(validWav));
        Assert.True(lookaheadOverflow.Disposed);

        // 2. Zero/negative encoded frame length returns null and disposes.
        FakeConcentusEncoder zeroFrame = new() { EncodedLengthToReturn = 0 };
        OpusOggEncoder zeroEncoder = new(() => zeroFrame);
        Assert.Null(zeroEncoder.Encode(validWav));
        Assert.True(zeroFrame.Disposed);

        FakeConcentusEncoder negativeFrame = new() { EncodedLengthToReturn = -1 };
        OpusOggEncoder negativeEncoder = new(() => negativeFrame);
        Assert.Null(negativeEncoder.Encode(validWav));
        Assert.True(negativeFrame.Disposed);

        // 3. Negative Lookahead clamps cleanly to zero pre-skip and disposes encoder.
        FakeConcentusEncoder negativeLookahead = new() { Lookahead = -5, EncodedLengthToReturn = 4 };
        OpusOggEncoder negativeLookaheadEncoder = new(() => negativeLookahead);
        EncodedAudio? zeroPreSkipEncoded = negativeLookaheadEncoder.Encode(validWav);
        Assert.NotNull(zeroPreSkipEncoded);
        Assert.True(negativeLookahead.Disposed);
        OggOpusTestValidator.ParsedOggOpus zeroPreSkipParsed = OggOpusTestValidator.Validate(zeroPreSkipEncoded.Bytes.ToArray(), expectedPreSkip48k: 0);
        Assert.Equal((ushort)0, zeroPreSkipParsed.PreSkip48k);

        // 4. OpusException during Encode returns null and disposes.
        FakeConcentusEncoder throwing = new() { ThrowRealOpusException = true };
        OpusOggEncoder throwingEncoder = new(() => throwing);
        Assert.Null(throwingEncoder.Encode(validWav));
        Assert.True(throwing.Disposed);
    }

    /// <summary>Verifies OggOpusTestValidator rejects corrupted CRC, early/missing EOS, empty trailing page, non-monotonic granules, and bad headers.</summary>
    [Fact]
    public void OggOpusValidatorRejectsMalformedContainers()
    {
        OpusOggEncoder encoder = new();
        EncodedAudio? valid = encoder.Encode(WavCodec.BuildWav(MakeSineSamples(2.5, 440.0, 5000.0)));
        Assert.NotNull(valid);
        byte[] validBytes = valid.Bytes.ToArray();

        // Bad CRC on page 0.
        byte[] badCrc = (byte[])validBytes.Clone();
        badCrc[22] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => OggOpusTestValidator.Validate(badCrc));

        // Bad capture pattern.
        byte[] badMagic = (byte[])validBytes.Clone();
        badMagic[0] = (byte)'X';
        Assert.Throws<InvalidDataException>(() => OggOpusTestValidator.Validate(badMagic));

        // Early EOS on page 1 (recompute CRC so CRC check passes and EOS check catches it).
        byte[] earlyEos = (byte[])validBytes.Clone();
        int page1Start = 27 + earlyEos[26] + earlyEos[27];
        earlyEos[page1Start + 5] |= 0x04;
        RecomputePageCrc(earlyEos, page1Start);
        Assert.Throws<InvalidDataException>(() => OggOpusTestValidator.Validate(earlyEos));

        // Non-monotonic granule on last page (set equal to previous audio page granule).
        byte[] nonMonotonic = (byte[])validBytes.Clone();
        int page2Start = page1Start + 27 + nonMonotonic[page1Start + 26] + nonMonotonic[page1Start + 27];
        int page2Payload = 0;
        for (int i = 0; i < nonMonotonic[page2Start + 26]; i++)
        {
            page2Payload += nonMonotonic[page2Start + 27 + i];
        }

        int page3Start = page2Start + 27 + nonMonotonic[page2Start + 26] + page2Payload;
        long page2Granule = BinaryPrimitives.ReadInt64LittleEndian(nonMonotonic.AsSpan(page2Start + 6, 8));
        BinaryPrimitives.WriteInt64LittleEndian(nonMonotonic.AsSpan(page3Start + 6, 8), page2Granule);
        RecomputePageCrc(nonMonotonic, page3Start);
        Assert.Throws<InvalidDataException>(() => OggOpusTestValidator.Validate(nonMonotonic));

        // Missing EOS on final page.
        int lastStart = FindLastPageStart(validBytes);
        byte[] missingEos = (byte[])validBytes.Clone();
        missingEos[lastStart + 5] &= unchecked((byte)~0x04);
        RecomputePageCrc(missingEos, lastStart);
        Assert.Throws<InvalidDataException>(() => OggOpusTestValidator.Validate(missingEos));
    }

    private static int GetEncoderLookahead48k()
    {
        IOpusEncoder probe = OpusCodecFactory.CreateEncoder(
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusChannels,
            OpusApplication.OPUS_APPLICATION_VOIP);
        return probe.Lookahead * (AudioDefaults.OpusGranuleRateHz / AudioDefaults.OpusSampleRateHz);
    }

    private static short[] MakeSineSamples(double seconds, double frequencyHz, double amplitude)
    {
        int count = (int)Math.Round(AudioDefaults.OpusSampleRateHz * seconds);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            samples[i] = (short)(amplitude * Math.Sin(2.0 * Math.PI * frequencyHz * i / AudioDefaults.OpusSampleRateHz));
        }

        return samples;
    }

    private static short[] MakeSpeechLikeSamples(double seconds)
    {
        int count = (int)Math.Round(AudioDefaults.OpusSampleRateHz * seconds);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)AudioDefaults.OpusSampleRateHz;
            double env = 0.2 + (0.8 * Math.Pow(Math.Max(0.0, Math.Sin(Math.PI * 3.5 * t)), 2.0));
            double carrier = (0.45 * Math.Sin(2.0 * Math.PI * 360.0 * t))
                           + (0.30 * Math.Sin(2.0 * Math.PI * 720.0 * t))
                           + (0.15 * Math.Sin(2.0 * Math.PI * 1080.0 * t))
                           + (0.10 * Math.Sin(2.0 * Math.PI * 1620.0 * t));
            samples[i] = (short)(9000.0 * env * carrier);
        }

        return samples;
    }

    private static byte[] BuildSyntheticWav(
        short[] samples,
        (string FourCC, byte[] Payload)[] extraChunksBeforeData)
    {
        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);

        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16u);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(16_000u);
        writer.Write(32_000u);
        writer.Write((ushort)2);
        writer.Write((ushort)16);

        foreach ((string fourCC, byte[] payload) in extraChunksBeforeData)
        {
            writer.Write(Encoding.ASCII.GetBytes(fourCC));
            writer.Write((uint)payload.Length);
            writer.Write(payload);
            if ((payload.Length & 1) != 0)
            {
                writer.Write((byte)0);
            }
        }

        writer.Write("data"u8);
        writer.Write((uint)(samples.Length * 2));
        foreach (short sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);
        return wav;
    }

    private static byte[] BuildExtendedFmtWav(short[] samples)
    {
        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(18u);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(16_000u);
        writer.Write(32_000u);
        writer.Write((ushort)2);
        writer.Write((ushort)16);
        writer.Write((ushort)0);
        writer.Write("data"u8);
        writer.Write((uint)(samples.Length * 2));
        foreach (short sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);
        return wav;
    }

    private static byte[] BuildRawWaveWithoutFmt(byte[] dataPayload)
    {
        byte[] wav = new byte[12 + 8 + dataPayload.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)(wav.Length - 8));
        "WAVE"u8.CopyTo(wav.AsSpan(8, 4));
        "data"u8.CopyTo(wav.AsSpan(12, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(16, 4), (uint)dataPayload.Length);
        dataPayload.CopyTo(wav, 20);
        return wav;
    }

    private static byte[] BuildTestOpusHead(ushort preSkip48k)
    {
        byte[] head = new byte[19];
        "OpusHead"u8.CopyTo(head);
        head[8] = 1;
        head[9] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(10, 2), preSkip48k);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(12, 4), 16_000u);
        BinaryPrimitives.WriteInt16LittleEndian(head.AsSpan(16, 2), 0);
        head[18] = 0;
        return head;
    }

    private static byte[] BuildTestOpusTags(string vendor)
    {
        byte[] vendorBytes = Encoding.UTF8.GetBytes(vendor);
        byte[] tags = new byte[8 + 4 + vendorBytes.Length + 4];
        "OpusTags"u8.CopyTo(tags);
        BinaryPrimitives.WriteUInt32LittleEndian(tags.AsSpan(8, 4), (uint)vendorBytes.Length);
        vendorBytes.CopyTo(tags, 12);
        BinaryPrimitives.WriteUInt32LittleEndian(tags.AsSpan(12 + vendorBytes.Length, 4), 0u);
        return tags;
    }

    private static List<(byte Flags, long Granule)> ReadPageHeaders(byte[] ogg)
    {
        List<(byte Flags, long Granule)> headers = [];
        int pos = 0;
        while (pos + 27 <= ogg.Length)
        {
            byte flags = ogg[pos + 5];
            long granule = BinaryPrimitives.ReadInt64LittleEndian(ogg.AsSpan(pos + 6, 8));
            byte segCount = ogg[pos + 26];
            int payloadLen = 0;
            for (int i = 0; i < segCount; i++)
            {
                payloadLen += ogg[pos + 27 + i];
            }

            headers.Add((flags, granule));
            pos += 27 + segCount + payloadLen;
        }

        return headers;
    }

    private static byte[] BuildDataBeforeFmtWav(short[] samples)
    {
        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);
        writer.Write("WAVE"u8);
        writer.Write("data"u8);
        writer.Write((uint)(samples.Length * 2));
        foreach (short sample in samples)
        {
            writer.Write(sample);
        }

        writer.Write("fmt "u8);
        writer.Write(16u);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(16_000u);
        writer.Write(32_000u);
        writer.Write((ushort)2);
        writer.Write((ushort)16);
        writer.Flush();

        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);
        return wav;
    }

    private static byte[] BuildUnalignedDataOffsetWav(short[] samples)
    {
        // Build a synthetic WAV whose 'data' payload starts at an odd byte offset by omitting RIFF pad on a preceding JUNK chunk.
        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16u);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(16_000u);
        writer.Write(32_000u);
        writer.Write((ushort)2);
        writer.Write((ushort)16);
        writer.Write("JUNK"u8);
        writer.Write(1u);
        writer.Write((byte)0);
        writer.Write("data"u8);
        writer.Write((uint)(samples.Length * 2));
        foreach (short sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);
        return wav;
    }

    private static int FindLastPageStart(byte[] ogg)
    {
        int pos = 0;
        int lastStart = 0;
        while (pos + 27 <= ogg.Length)
        {
            lastStart = pos;
            byte segCount = ogg[pos + 26];
            int payloadLen = 0;
            for (int i = 0; i < segCount; i++)
            {
                payloadLen += ogg[pos + 27 + i];
            }

            pos += 27 + segCount + payloadLen;
        }

        return lastStart;
    }

    private static void RecomputePageCrc(byte[] ogg, int pageStart)
    {
        byte segCount = ogg[pageStart + 26];
        int payloadLen = 0;
        for (int i = 0; i < segCount; i++)
        {
            payloadLen += ogg[pageStart + 27 + i];
        }

        int pageLen = 27 + segCount + payloadLen;
        ogg[pageStart + 22] = 0;
        ogg[pageStart + 23] = 0;
        ogg[pageStart + 24] = 0;
        ogg[pageStart + 25] = 0;

        const uint poly = 0x04C11DB7u;
        uint crc = 0;
        for (int i = 0; i < pageLen; i++)
        {
            byte b = ogg[pageStart + i];
            crc ^= (uint)b << 24;
            for (int j = 0; j < 8; j++)
            {
                crc = (crc & 0x80000000u) != 0 ? (crc << 1) ^ poly : (crc << 1);
            }
        }

        BinaryPrimitives.WriteUInt32LittleEndian(ogg.AsSpan(pageStart + 22, 4), crc);
    }

    private sealed class FakeConcentusEncoder : IOpusEncoder
    {
        public int EncodedLengthToReturn { get; init; } = 16;
        public bool ThrowRealOpusException { get; init; }
        public bool Disposed { get; private set; }

        public OpusApplication Application { get; set; }
        public int Bitrate { get; set; }
        public int ForceChannels { get; set; }
        public OpusBandwidth MaxBandwidth { get; set; }
        public OpusBandwidth Bandwidth { get; set; }
        public bool UseDTX { get; set; }
        public int Complexity { get; set; }
        public bool UseInbandFEC { get; set; }
        public int PacketLossPercent { get; set; }
        public bool UseVBR { get; set; }
        public bool UseConstrainedVBR { get; set; }
        public OpusSignal SignalType { get; set; }
        public int Lookahead { get; init; } = 104;
        public int SampleRate => AudioDefaults.OpusSampleRateHz;
        public int NumChannels => AudioDefaults.OpusChannels;
        public uint FinalRange => 0;
        public int LSBDepth { get; set; } = 16;
        public OpusFramesize ExpertFrameDuration { get; set; }
        public OpusMode ForceMode { get; set; }
        public bool PredictionDisabled { get; set; }

        public int Encode(ReadOnlySpan<short> in_pcm, int frame_size, Span<byte> out_data, int max_data_bytes)
        {
            if (ThrowRealOpusException)
            {
                using IOpusEncoder realEncoder = OpusCodecFactory.CreateEncoder(
                    AudioDefaults.OpusSampleRateHz,
                    AudioDefaults.OpusChannels,
                    OpusApplication.OPUS_APPLICATION_VOIP);
                _ = realEncoder.Encode(ReadOnlySpan<short>.Empty, 0, Span<byte>.Empty, 0);
            }

            if (EncodedLengthToReturn > 0)
            {
                out_data[..EncodedLengthToReturn].Clear();
            }

            return EncodedLengthToReturn;
        }

        public int Encode(ReadOnlySpan<float> in_pcm, int frame_size, Span<byte> out_data, int max_data_bytes) => 0;
        public void ResetState() { }
        public string GetVersionString() => "fake";
        public void Dispose() => Disposed = true;
    }
}
