using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Concentus;
using Concentus.Enums;
using Svaram.Audio;

namespace EncodeBenchmark;

internal static class Program
{
    private const int WarmupRuns = 2;
    private const int BenchmarkRuns = 5;

    public static int Main()
    {
#if DEBUG
        const string buildConfig = "Debug";
#else
        const string buildConfig = "Release";
#endif

        using IOpusEncoder probe = OpusCodecFactory.CreateEncoder(
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusChannels,
            OpusApplication.OPUS_APPLICATION_VOIP);
        int defaultBeforeBitrate = probe.Complexity;
        probe.Bitrate = AudioDefaults.OpusBitrateBps;
        int defaultAfterBitrate = probe.Complexity;

        Console.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "EncodeBenchmark ({0}, .NET {1}, {2}, {3})",
            buildConfig,
            Environment.Version,
            RuntimeInformation.OSDescription.Trim(),
            RuntimeInformation.ProcessArchitecture));
        Console.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "Config: {0} Hz mono, {1} bps, {2} ms frames, AudioDefaults.OpusComplexity={3} (Concentus VOIP default={4}, after Bitrate={5})",
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusBitrateBps,
            AudioDefaults.OpusFrameDurationMs,
            AudioDefaults.OpusComplexity,
            defaultBeforeBitrate,
            defaultAfterBitrate));
        Console.WriteLine();

        byte[] wav10s = WavCodec.BuildWav(MakeSpeechLikeSamples(10.0));
        byte[] wav60s = WavCodec.BuildWav(MakeSpeechLikeSamples(60.0));

        RunSuite("OpusOggEncoder (AudioDefaults)", new OpusOggEncoder(), wav10s, wav60s);

        return 0;
    }

    private static void RunSuite(string label, OpusOggEncoder encoder, byte[] wav10s, byte[] wav60s)
    {
        Console.WriteLine($"== {label} ==");
        RunCase("10 s", 10.0, encoder, wav10s);
        RunCase("60 s", 60.0, encoder, wav60s);
    }

    private static void RunCase(string clipLabel, double durationSeconds, OpusOggEncoder encoder, byte[] wavBytes)
    {
        for (int i = 0; i < WarmupRuns; i++)
        {
            _ = encoder.Encode(wavBytes);
        }

        double[] timingsMs = new double[BenchmarkRuns];
        int oggBytes = 0;

        for (int i = 0; i < BenchmarkRuns; i++)
        {
            long start = Stopwatch.GetTimestamp();
            EncodedAudio? encoded = encoder.Encode(wavBytes);
            double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            if (encoded is null || encoded.Bytes.IsEmpty || !string.Equals(encoded.MimeType, AudioDefaults.OpusOggMimeType, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Encode failed for {clipLabel} clip on run {i + 1}.");
            }

            timingsMs[i] = elapsedMs;
            oggBytes = encoded.Bytes.Length;
        }

        Array.Sort(timingsMs);
        double minMs = timingsMs[0];
        double medianMs = timingsMs[timingsMs.Length / 2];
        double meanMs = timingsMs.Average();
        double maxMs = timingsMs[^1];
        double ratio = (double)wavBytes.Length / oggBytes;
        double realtimeX = (durationSeconds * 1000.0) / medianMs;

        Console.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "  {0,-4} | wav={1,9:N0} B | ogg={2,7:N0} B ({3,4:F1}x) | min={4,6:F2} ms | median={5,6:F2} ms | mean={6,6:F2} ms | max={7,6:F2} ms | {8,6:F1}x RT",
            clipLabel,
            wavBytes.Length,
            oggBytes,
            ratio,
            minMs,
            medianMs,
            meanMs,
            maxMs,
            realtimeX));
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
}
