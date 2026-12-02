namespace Svaram.Audio;

/// <summary>Streams multi-channel float or PCM16 audio through a Kaiser-windowed sinc anti-alias resampler to mono PCM16.</summary>
public sealed class AudioResampler
{
    private const double Int16Scale = 32_768.0;
    private const double KaiserBeta = 6.5;
    private const int MaxPrecomputedPhases = 512;

    private readonly long _stepNum;
    private readonly long _stepDen;
    private readonly bool _isPassthrough;
    private readonly int _halfWidth;
    private readonly int _tapsPerPhase;
    private readonly double _normalizedCutoff;
    private readonly double _kaiserDenominator;
    private readonly double[][]? _phaseBank;
    private readonly double[] _scratchKernel;
    private readonly double[] _partialFrame;

    private int _partialCount;
    private double[] _history;
    private long _baseFrameIndex;
    private int _historyCount;
    private long _totalFramesReceived;
    private long _nextOutputIndex;
    private short[] _outputBuffer;
    private int _outputHead;
    private int _outputCount;
    private bool _flushed;

    /// <summary>Initializes a streaming resampler from the specified input rate and channel count to mono PCM16.</summary>
    public AudioResampler(
        int inputSampleRate,
        int inputChannels,
        int outputSampleRate = AudioDefaults.TargetSampleRateHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputSampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputChannels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputSampleRate);

        InputSampleRate = inputSampleRate;
        InputChannels = inputChannels;
        OutputSampleRate = outputSampleRate;

        int divisor = GreatestCommonDivisor(inputSampleRate, outputSampleRate);
        _stepNum = inputSampleRate / divisor;
        _stepDen = outputSampleRate / divisor;
        _isPassthrough = inputSampleRate == outputSampleRate;

        if (_isPassthrough)
        {
            _halfWidth = 0;
            _tapsPerPhase = 1;
            _normalizedCutoff = 0.5;
            _kaiserDenominator = 1.0;
            _scratchKernel = [];
        }
        else
        {
            int maxRate = Math.Max(inputSampleRate, outputSampleRate);
            _halfWidth = Math.Clamp((int)Math.Ceiling(0.0014 * maxRate), 16, 512);
            _tapsPerPhase = (_halfWidth * 2) + 2;

            double cutoffHz = inputSampleRate > outputSampleRate
                ? 0.415 * outputSampleRate
                : 0.43 * inputSampleRate;
            _normalizedCutoff = Math.Min(cutoffHz, 0.49 * inputSampleRate) / inputSampleRate;
            _kaiserDenominator = ModifiedBesselI0(KaiserBeta);
            _scratchKernel = new double[_tapsPerPhase];

            if (_stepDen <= MaxPrecomputedPhases)
            {
                _phaseBank = new double[_stepDen][];
                for (int p = 0; p < _stepDen; p++)
                {
                    double[] kernel = new double[_tapsPerPhase];
                    BuildKernel((double)p / _stepDen, kernel);
                    _phaseBank[p] = kernel;
                }
            }
        }

        _partialFrame = new double[inputChannels];
        _history = new double[Math.Max(1024, (_halfWidth * 4) + 256)];
        _outputBuffer = new short[1024];
    }

    /// <summary>Gets the configured input sample rate in hertz.</summary>
    public int InputSampleRate { get; }

    /// <summary>Gets the configured interleaved input channel count.</summary>
    public int InputChannels { get; }

    /// <summary>Gets the configured mono output sample rate in hertz.</summary>
    public int OutputSampleRate { get; }

    /// <summary>Gets the number of resampled mono PCM16 samples currently queued for reading.</summary>
    public int AvailableSamples => _outputCount;

    /// <summary>Resamples a complete interleaved floating-point buffer in one shot.</summary>
    public static short[] Resample(
        ReadOnlySpan<float> interleavedSamples,
        int inputSampleRate,
        int inputChannels,
        int outputSampleRate = AudioDefaults.TargetSampleRateHz)
    {
        AudioResampler resampler = new(inputSampleRate, inputChannels, outputSampleRate);
        resampler.Push(interleavedSamples);
        return resampler.FlushAndDrain();
    }

    /// <summary>Resamples a complete interleaved signed 16-bit PCM buffer in one shot.</summary>
    public static short[] Resample(
        ReadOnlySpan<short> interleavedSamples,
        int inputSampleRate,
        int inputChannels,
        int outputSampleRate = AudioDefaults.TargetSampleRateHz)
    {
        AudioResampler resampler = new(inputSampleRate, inputChannels, outputSampleRate);
        resampler.Push(interleavedSamples);
        return resampler.FlushAndDrain();
    }

    /// <summary>Pushes a block of interleaved normalized floating-point samples into the streaming resampler.</summary>
    public void Push(ReadOnlySpan<float> interleavedSamples)
    {
        EnsureNotFlushed();
        if (interleavedSamples.IsEmpty)
        {
            return;
        }

        for (int i = 0; i < interleavedSamples.Length; i++)
        {
            float raw = interleavedSamples[i];
            double value = float.IsFinite(raw) ? raw : 0.0;
            PushScalarSample(value);
        }

        EmitReadySamples(flushing: false);
    }

    /// <summary>Pushes a block of interleaved signed 16-bit PCM samples into the streaming resampler.</summary>
    public void Push(ReadOnlySpan<short> interleavedSamples)
    {
        EnsureNotFlushed();
        if (interleavedSamples.IsEmpty)
        {
            return;
        }

        for (int i = 0; i < interleavedSamples.Length; i++)
        {
            PushScalarSample(interleavedSamples[i] / Int16Scale);
        }

        EmitReadySamples(flushing: false);
    }

    /// <summary>Copies up to <paramref name="destination"/> length available mono PCM16 output samples and advances the read cursor.</summary>
    public int Read(Span<short> destination)
    {
        if (destination.IsEmpty || _outputCount == 0)
        {
            return 0;
        }

        int toCopy = Math.Min(destination.Length, _outputCount);
        _outputBuffer.AsSpan(_outputHead, toCopy).CopyTo(destination);
        _outputHead += toCopy;
        _outputCount -= toCopy;
        if (_outputCount == 0)
        {
            _outputHead = 0;
        }

        return toCopy;
    }

    /// <summary>Removes and returns all currently available mono PCM16 output samples.</summary>
    public short[] Drain()
    {
        if (_outputCount == 0)
        {
            return [];
        }

        short[] result = _outputBuffer.AsSpan(_outputHead, _outputCount).ToArray();
        _outputHead = 0;
        _outputCount = 0;
        return result;
    }

    /// <summary>Finalizes the stream and emits any remaining tail samples using zero-padding beyond the last input frame.</summary>
    public void Flush()
    {
        if (_flushed)
        {
            return;
        }

        _flushed = true;
        EmitReadySamples(flushing: true);
    }

    /// <summary>Flushes remaining tail samples and returns all available mono PCM16 output.</summary>
    public short[] FlushAndDrain()
    {
        Flush();
        return Drain();
    }

    /// <summary>Clears all buffered input/output state so the resampler can process a fresh stream.</summary>
    public void Reset()
    {
        _partialCount = 0;
        _baseFrameIndex = 0;
        _historyCount = 0;
        _totalFramesReceived = 0;
        _nextOutputIndex = 0;
        _outputHead = 0;
        _outputCount = 0;
        _flushed = false;
    }

    private void EnsureNotFlushed()
    {
        if (_flushed)
        {
            throw new InvalidOperationException("Cannot push samples after Flush() without calling Reset().");
        }
    }

    private void PushScalarSample(double monoNormalizedSample)
    {
        if (InputChannels == 1)
        {
            AppendMonoFrame(monoNormalizedSample);
            return;
        }

        _partialFrame[_partialCount++] = monoNormalizedSample;
        if (_partialCount == InputChannels)
        {
            double sum = 0.0;
            for (int c = 0; c < InputChannels; c++)
            {
                sum += _partialFrame[c];
            }

            _partialCount = 0;
            AppendMonoFrame(sum / InputChannels);
        }
    }

    private void AppendMonoFrame(double normalizedMono)
    {
        if (_historyCount == _history.Length)
        {
            int newCapacity = _history.Length * 2;
            Array.Resize(ref _history, newCapacity);
        }

        _history[_historyCount++] = normalizedMono;
        _totalFramesReceived++;
    }

    private void EmitReadySamples(bool flushing)
    {
        while (true)
        {
            long num = _nextOutputIndex * _stepNum;
            long baseIdx = num / _stepDen;

            if (flushing)
            {
                if (baseIdx >= _totalFramesReceived)
                {
                    break;
                }
            }
            else if (baseIdx + _halfWidth + 1 >= _totalFramesReceived)
            {
                break;
            }

            double sampleNormalized;
            if (_isPassthrough)
            {
                sampleNormalized = GetHistorySample(baseIdx);
            }
            else
            {
                long rem = num % _stepDen;
                ReadOnlySpan<double> kernel = GetKernelForPhase(rem);
                double sum = 0.0;
                for (int i = 0; i < _tapsPerPhase; i++)
                {
                    long inputIdx = baseIdx + (i - _halfWidth);
                    double inputVal = GetHistorySample(inputIdx);
                    if (inputVal != 0.0)
                    {
                        sum += inputVal * kernel[i];
                    }
                }

                sampleNormalized = sum;
            }

            AppendOutputSample(QuantizeToInt16(sampleNormalized));
            _nextOutputIndex++;
        }

        TrimConsumedHistory();
    }

    private double GetHistorySample(long globalIndex)
    {
        if (globalIndex < 0 || globalIndex >= _totalFramesReceived)
        {
            return 0.0;
        }

        int localIndex = (int)(globalIndex - _baseFrameIndex);
        return _history[localIndex];
    }

    private void TrimConsumedHistory()
    {
        long nextNum = _nextOutputIndex * _stepNum;
        long nextBaseIdx = nextNum / _stepDen;
        long keepFrom = Math.Max(0L, Math.Min(_totalFramesReceived, nextBaseIdx - _halfWidth));
        if (keepFrom <= _baseFrameIndex)
        {
            return;
        }

        int dropCount = (int)(keepFrom - _baseFrameIndex);
        if (dropCount >= _historyCount)
        {
            _historyCount = 0;
            _baseFrameIndex = keepFrom;
            return;
        }

        // Compact only when dropped prefix is sizeable to keep streaming O(N) without excessive memmove.
        if (dropCount >= 256 || _historyCount - dropCount <= 256)
        {
            int remaining = _historyCount - dropCount;
            Array.Copy(_history, dropCount, _history, 0, remaining);
            _historyCount = remaining;
            _baseFrameIndex = keepFrom;
        }
    }

    private void AppendOutputSample(short sample)
    {
        if (_outputHead + _outputCount == _outputBuffer.Length)
        {
            if (_outputHead > 0 && _outputHead >= _outputBuffer.Length / 2)
            {
                Array.Copy(_outputBuffer, _outputHead, _outputBuffer, 0, _outputCount);
                _outputHead = 0;
            }
            else
            {
                short[] grown = new short[_outputBuffer.Length * 2];
                Array.Copy(_outputBuffer, _outputHead, grown, 0, _outputCount);
                _outputBuffer = grown;
                _outputHead = 0;
            }
        }

        _outputBuffer[_outputHead + _outputCount] = sample;
        _outputCount++;
    }

    private ReadOnlySpan<double> GetKernelForPhase(long phaseRemainder)
    {
        if (_phaseBank is not null)
        {
            return _phaseBank[phaseRemainder];
        }

        BuildKernel((double)phaseRemainder / _stepDen, _scratchKernel);
        return _scratchKernel;
    }

    private void BuildKernel(double fractionalPhase, Span<double> destination)
    {
        double windowRadius = _halfWidth + 1.0;
        double weightSum = 0.0;

        for (int i = 0; i < _tapsPerPhase; i++)
        {
            int j = i - _halfWidth;
            double distance = j - fractionalPhase;
            if (Math.Abs(distance) >= windowRadius)
            {
                destination[i] = 0.0;
                continue;
            }

            double sincArg = 2.0 * _normalizedCutoff * distance;
            double sincVal = Math.Abs(sincArg) < 1e-12
                ? 1.0
                : Math.Sin(Math.PI * sincArg) / (Math.PI * sincArg);
            double ideal = 2.0 * _normalizedCutoff * sincVal;

            double ratio = distance / windowRadius;
            double inside = Math.Max(0.0, 1.0 - (ratio * ratio));
            double window = ModifiedBesselI0(KaiserBeta * Math.Sqrt(inside)) / _kaiserDenominator;

            double tap = ideal * window;
            destination[i] = tap;
            weightSum += tap;
        }

        if (weightSum > 0.0)
        {
            double invSum = 1.0 / weightSum;
            for (int i = 0; i < destination.Length; i++)
            {
                destination[i] *= invSum;
            }
        }
    }

    private static short QuantizeToInt16(double normalized)
    {
        double scaled = Math.Round(normalized * Int16Scale, MidpointRounding.AwayFromZero);
        double clamped = Math.Clamp(scaled, short.MinValue, short.MaxValue);
        return (short)clamped;
    }

    private static double ModifiedBesselI0(double x)
    {
        double halfX = x * 0.5;
        double term = 1.0;
        double sum = 1.0;
        for (int k = 1; k <= 32; k++)
        {
            term *= (halfX / k) * (halfX / k);
            sum += term;
            if (term <= sum * 1e-16)
            {
                break;
            }
        }

        return sum;
    }

    private static int GreatestCommonDivisor(int a, int b)
    {
        while (b != 0)
        {
            int temp = a % b;
            a = b;
            b = temp;
        }

        return a;
    }
}
