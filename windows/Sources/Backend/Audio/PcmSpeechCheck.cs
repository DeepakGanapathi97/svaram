using System.Buffers.Binary;

namespace Svaram.Audio;

/// <summary>Validates captured 16 kHz mono 16-bit PCM WAV buffers for audible speech energy.</summary>
public static class PcmSpeechCheck
{
    /// <summary>Returns whether the WAV buffer contains at least three 50 ms windows above the RMS threshold and peak amplitude above 1200.</summary>
    // macOS: AudioCodec.hasAudibleSpeech(in:)
    public static bool HasAudibleSpeech(ReadOnlySpan<byte> wavData)
    {
        if (wavData.Length <= AudioDefaults.WavHeaderBytes)
        {
            return false;
        }

        int dataStart;
        int dataEnd;
        if (WavCodec.FindDataChunk(wavData) is { } dataChunk)
        {
            dataStart = dataChunk.PayloadOffset;
            long expectedEnd = (long)dataChunk.PayloadOffset + Math.Max(0L, dataChunk.PayloadSize);
            dataEnd = (expectedEnd > dataStart && expectedEnd <= wavData.Length)
                ? (int)expectedEnd
                : wavData.Length;
        }
        else
        {
            dataStart = AudioDefaults.WavHeaderBytes;
            dataEnd = wavData.Length;
        }

        if (dataStart >= dataEnd)
        {
            return false;
        }

        int sampleCount = (dataEnd - dataStart) / 2;
        const int windowSize = AudioDefaults.PcmWindowSamples;
        if (sampleCount < windowSize)
        {
            return false;
        }

        int totalWindows = sampleCount / windowSize;
        int voicedWindows = 0;
        double maxPeak = 0.0;

        for (int w = 0; w < totalWindows; w++)
        {
            double sumSquare = 0.0;
            int sampleOffset = w * windowSize;
            for (int i = 0; i < windowSize; i++)
            {
                int byteIdx = dataStart + ((sampleOffset + i) * 2);
                double sample = BinaryPrimitives.ReadInt16LittleEndian(wavData.Slice(byteIdx, 2));
                double absVal = Math.Abs(sample);
                if (absVal > maxPeak)
                {
                    maxPeak = absVal;
                }

                sumSquare += sample * sample;
            }

            double rms = Math.Sqrt(sumSquare / windowSize);
            if (rms > AudioDefaults.PcmRmsThreshold)
            {
                voicedWindows++;
            }
        }

        return voicedWindows >= AudioDefaults.PcmRequiredVoicedWindows && maxPeak > AudioDefaults.PcmPeakThreshold;
    }
}
