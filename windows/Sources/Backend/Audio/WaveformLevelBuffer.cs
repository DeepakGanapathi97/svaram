namespace Svaram.Audio;

/// <summary>Maintains the fixed-length rolling waveform level buffer matching macOS AudioCaptureService.waveformLevels.</summary>
public sealed class WaveformLevelBuffer
{
    private readonly double[] _levels;

    /// <summary>Initializes a rolling waveform buffer filled with the resting bar level.</summary>
    public WaveformLevelBuffer(
        int barCount = AudioDefaults.WaveformBarCount,
        double initialLevel = AudioDefaults.InitialWaveformLevel)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(barCount);
        _levels = new double[barCount];
        Fill(_levels, initialLevel);
        InitialLevel = initialLevel;
        Levels = Array.AsReadOnly((double[])_levels.Clone());
    }

    /// <summary>Gets the initial/reset bar level.</summary>
    public double InitialLevel { get; }

    /// <summary>Gets the current immutable snapshot of rolling waveform bar levels.</summary>
    public IReadOnlyList<double> Levels { get; private set; }

    /// <summary>Applies the meter curve to an average dBFS measurement, shifts the buffer left, and returns the new snapshot.</summary>
    public IReadOnlyList<double> PushPower(double averagePowerDbfs) =>
        PushLevel(MeterMath.CurveLevel(averagePowerDbfs));

    /// <summary>Appends a pre-curved level in [0.10, 1.0], drops the oldest bar, and returns the new immutable snapshot.</summary>
    public IReadOnlyList<double> PushLevel(double curvedLevel)
    {
        double clamped = double.IsNaN(curvedLevel)
            ? AudioDefaults.MeterCurveFloor
            : Math.Clamp(curvedLevel, AudioDefaults.MeterCurveFloor, AudioDefaults.MeterCurveCeiling);

        Array.Copy(_levels, 1, _levels, 0, _levels.Length - 1);
        _levels[^1] = clamped;
        IReadOnlyList<double> snapshot = Array.AsReadOnly((double[])_levels.Clone());
        Levels = snapshot;
        return snapshot;
    }

    /// <summary>Resets every bar back to the initial resting level and returns the new immutable snapshot.</summary>
    public IReadOnlyList<double> Reset()
    {
        Fill(_levels, InitialLevel);
        IReadOnlyList<double> snapshot = Array.AsReadOnly((double[])_levels.Clone());
        Levels = snapshot;
        return snapshot;
    }

    private static void Fill(double[] target, double value)
    {
        Array.Fill(target, value);
    }
}
