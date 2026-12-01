namespace Svaram.Audio;

/// <summary>Computes RMS and peak dBFS levels from PCM frames and maps dBFS to the floating pill meter curve.</summary>
public static class MeterMath
{
    private const double Int16FullScale = 32_768.0;

    /// <summary>Computes average (RMS) and peak dBFS levels in [-160, 0] for a signed 16-bit PCM frame.</summary>
    // Formula: avgDb = 20 * log10(sqrt(mean((sample / 32768)^2))), peakDb = 20 * log10(max(|sample| / 32768)),
    // floored at -160 dBFS. Matches Apple AVAudioRecorder averagePower/peakPower (AudioQueue level meters compute
    // RMS and peak dBFS relative to signed 16-bit full scale, returning -160 dBFS for digital silence and 0 dBFS for full scale).
    public static (float AveragePowerDbfs, float PeakPowerDbfs) MeasureFrameDbfs(ReadOnlySpan<short> samples)
    {
        if (samples.IsEmpty)
        {
            return (AudioDefaults.MinPowerDbfs, AudioDefaults.MinPowerDbfs);
        }

        double sumSquare = 0.0;
        double maxAbs = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            double normalized = Math.Abs((double)samples[i]) / Int16FullScale;
            if (normalized > maxAbs)
            {
                maxAbs = normalized;
            }

            sumSquare += normalized * normalized;
        }

        double rms = Math.Sqrt(sumSquare / samples.Length);
        return (AmplitudeToDbfs(rms), AmplitudeToDbfs(maxAbs));
    }

    /// <summary>Computes average (RMS) and peak dBFS levels in [-160, 0] for a normalized floating-point PCM frame.</summary>
    public static (float AveragePowerDbfs, float PeakPowerDbfs) MeasureFrameDbfs(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty)
        {
            return (AudioDefaults.MinPowerDbfs, AudioDefaults.MinPowerDbfs);
        }

        double sumSquare = 0.0;
        double maxAbs = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            float raw = samples[i];
            double normalized;
            if (float.IsNaN(raw))
            {
                normalized = 0.0;
            }
            else if (float.IsInfinity(raw))
            {
                normalized = 1.0;
            }
            else
            {
                normalized = Math.Abs((double)raw);
            }

            if (normalized > maxAbs)
            {
                maxAbs = normalized;
            }

            sumSquare += normalized * normalized;
        }

        double rms = Math.Sqrt(sumSquare / samples.Length);
        return (AmplitudeToDbfs(rms), AmplitudeToDbfs(maxAbs));
    }

    /// <summary>Converts a normalized linear amplitude in [0, 1] to decibels full scale clamped to [-160, 0].</summary>
    public static float AmplitudeToDbfs(double normalizedAmplitude)
    {
        if (double.IsNaN(normalizedAmplitude) || normalizedAmplitude <= 0.0)
        {
            return AudioDefaults.MinPowerDbfs;
        }

        if (double.IsPositiveInfinity(normalizedAmplitude))
        {
            return 0.0f;
        }

        double db = 20.0 * Math.Log10(normalizedAmplitude);
        return (float)Math.Clamp(db, AudioDefaults.MinPowerDbfs, 0.0);
    }

    /// <summary>Maps an average dBFS reading in [-52, -2] through the exponent-1.25 meter curve to [0.10, 1.0].</summary>
    // macOS: AudioCaptureService.sampleWaveform meter curve
    public static double CurveLevel(double averagePowerDbfs)
    {
        if (double.IsNaN(averagePowerDbfs))
        {
            return AudioDefaults.MeterCurveFloor;
        }

        double clamped = Math.Clamp(averagePowerDbfs, AudioDefaults.MeterCurveMinDbfs, AudioDefaults.MeterCurveMaxDbfs);
        double normalized = (clamped - AudioDefaults.MeterCurveMinDbfs)
            / (AudioDefaults.MeterCurveMaxDbfs - AudioDefaults.MeterCurveMinDbfs);
        double curved = Math.Pow(normalized, AudioDefaults.MeterCurveExponent);
        return Math.Clamp(curved, AudioDefaults.MeterCurveFloor, AudioDefaults.MeterCurveCeiling);
    }
}
