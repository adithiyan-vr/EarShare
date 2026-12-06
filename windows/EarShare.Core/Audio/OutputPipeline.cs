using EarShare.Core.Models;

namespace EarShare.Core.Audio;

/// <summary>
/// Audio pipeline for one extra output: fixed ring buffer, configurable delay,
/// drift-compensating fractional resampler, smooth volume ramp, and mute.
/// </summary>
public sealed class OutputPipeline
{
    private readonly AudioRingBuffer _ringBuffer;
    private readonly SyncController _syncController = new();
    private readonly string _deviceId;
    private readonly AudioDeviceType _deviceType;

    private volatile string _label;
    private volatile bool _isConnected = true;
    private volatile bool _isMuted;
    private volatile int _delayMs;
    private float _targetVolume;
    private float _currentGain;
    private readonly float _rampStepPerFrame;
    private double _fractionalPhase;
    private float _lastLeft;
    private float _lastRight;
    private bool _needsDelayPrime = true;

    private long _lastUnderrunSnapshot;
    private int _stutterWindowsRemaining;

    public OutputPipeline(OutputPipelineConfig config)
    {
        _deviceId = config.DeviceId;
        _label = config.Label;
        _deviceType = config.DeviceType;
        _targetVolume = AudioConfig.ClampGain(config.Volume);
        _isMuted = config.IsMuted;
        _delayMs = AudioConfig.ClampDelayMs(config.DelayMs);
        _currentGain = _isMuted ? 0f : _targetVolume;

        int capacityFrames = AudioConfig.MsToFrames(AudioConfig.MaxRingBufferMs);
        _ringBuffer = new AudioRingBuffer(capacityFrames, AudioConfig.Channels);

        int rampFrames = Math.Max(1, AudioConfig.MsToFrames(AudioConfig.VolumeRampMs));
        _rampStepPerFrame = 1.0f / rampFrames;
    }

    public string DeviceId => _deviceId;
    public string Label { get => _label; set => _label = value; }
    public AudioDeviceType DeviceType => _deviceType;
    public bool IsConnected { get => _isConnected; set => _isConnected = value; }

    public float Volume
    {
        get => Volatile.Read(ref _targetVolume);
        set => Volatile.Write(ref _targetVolume, AudioConfig.ClampGain(value));
    }

    public bool IsMuted
    {
        get => _isMuted;
        set => _isMuted = value;
    }

    public int DelayMs
    {
        get => _delayMs;
        set
        {
            int clamped = AudioConfig.ClampDelayMs(value);
            if (_delayMs != clamped)
            {
                _delayMs = clamped;
                // Re-target buffer fill smoothly via prime reset if empty or adjust on next sync tick.
            }
        }
    }

    public double TargetFillMs => AudioConfig.BaseBufferMs + _delayMs;
    public double BufferFillMs => _ringBuffer.BufferedMs;
    public long UnderrunCount => _ringBuffer.UnderrunCount;
    public long OverflowCount => _ringBuffer.OverflowCount;
    public double ResampleRatio => _syncController.CurrentResampleRatio;
    public bool IsStuttering => _stutterWindowsRemaining > 0;

    public void Reset()
    {
        _ringBuffer.Clear();
        _syncController.Reset();
        _fractionalPhase = 0.0;
        _lastLeft = 0f;
        _lastRight = 0f;
        _needsDelayPrime = true;
    }

    /// <summary>
    /// Called on the capture/bus thread to enqueue captured 48 kHz stereo float frames.
    /// </summary>
    public void PushCapturedSamples(ReadOnlySpan<float> interleavedStereoSamples)
    {
        if (interleavedStereoSamples.IsEmpty) return;

        if (_needsDelayPrime || _ringBuffer.BufferedFrames == 0)
        {
            int targetFrames = AudioConfig.MsToFrames(TargetFillMs);
            _ringBuffer.Clear();
            _ringBuffer.WriteSilence(targetFrames);
            _fractionalPhase = 0.0;
            _syncController.Reset(TargetFillMs);
            _needsDelayPrime = false;
        }

        _ringBuffer.Write(interleavedStereoSamples);
    }

    /// <summary>
    /// Adjusts the target delay immediately while sharing by inserting silence or trimming buffered frames,
    /// so US-2 slider movement is audible immediately.
    /// </summary>
    public void ApplyDelayImmediately(int newDelayMs)
    {
        int clamped = AudioConfig.ClampDelayMs(newDelayMs);
        int oldDelay = _delayMs;
        _delayMs = clamped;
        int deltaFrames = AudioConfig.MsToFrames(clamped - oldDelay);
        if (deltaFrames > 0)
        {
            _ringBuffer.WriteSilence(deltaFrames);
        }
        else if (deltaFrames < 0)
        {
            int trim = Math.Min(-deltaFrames, Math.Max(0, _ringBuffer.BufferedFrames - AudioConfig.MsToFrames(20)));
            if (trim > 0)
            {
                _ringBuffer.AdvanceRead(trim);
            }
        }
    }

    /// <summary>
    /// Called on the WASAPI render thread. Zero allocations, no blocking locks, no logging.
    /// </summary>
    public int PullRenderSamples(float[] destination, int requestedSampleCount)
    {
        int requestedFrames = requestedSampleCount / AudioConfig.Channels;
        if (requestedFrames <= 0) return 0;

        float desiredGain = _isMuted ? 0f : Volatile.Read(ref _targetVolume);
        double ratio = _syncController.CurrentResampleRatio;
        int framesWritten = 0;

        for (int i = 0; i < requestedFrames; i++)
        {
            int idx0 = (int)_fractionalPhase;
            int idx1 = idx0 + 1;

            if (!_ringBuffer.TryPeekFrame(idx0, out float l0, out float r0))
            {
                // Underrun: fill remaining output with silence, never loop old audio.
                Array.Clear(destination, framesWritten * AudioConfig.Channels, (requestedFrames - framesWritten) * AudioConfig.Channels);
                _ringBuffer.RecordUnderrun();
                _needsDelayPrime = true;
                _lastLeft = 0f;
                _lastRight = 0f;
                return requestedFrames * AudioConfig.Channels;
            }

            float l1 = l0;
            float r1 = r0;
            if (_ringBuffer.TryPeekFrame(idx1, out float nextL, out float nextR))
            {
                l1 = nextL;
                r1 = nextR;
            }

            float frac = (float)(_fractionalPhase - idx0);
            float sampleL = l0 + (l1 - l0) * frac;
            float sampleR = r0 + (r1 - r0) * frac;

            _currentGain = StepGain(_currentGain, desiredGain, _rampStepPerFrame);

            int outIdx = i * AudioConfig.Channels;
            destination[outIdx] = sampleL * _currentGain;
            destination[outIdx + 1] = sampleR * _currentGain;
            framesWritten++;

            _lastLeft = sampleL;
            _lastRight = sampleR;

            _fractionalPhase += ratio;
            int wholeAdvance = (int)_fractionalPhase;
            if (wholeAdvance > 0)
            {
                _ringBuffer.AdvanceRead(wholeAdvance);
                _fractionalPhase -= wholeAdvance;
            }
        }

        return requestedFrames * AudioConfig.Channels;
    }

    /// <summary>
    /// Called periodically from the control thread to update drift compensation and stutter status.
    /// </summary>
    public void UpdateSync()
    {
        if (!_isConnected) return;

        double fillMs = _ringBuffer.BufferedMs;
        if (fillMs > 0)
        {
            _syncController.Update(fillMs, TargetFillMs);
        }

        long currentUnderruns = _ringBuffer.UnderrunCount;
        long deltaUnderruns = currentUnderruns - _lastUnderrunSnapshot;
        _lastUnderrunSnapshot = currentUnderruns;

        if (deltaUnderruns >= AudioConfig.StutterUnderrunWindowThreshold)
        {
            _stutterWindowsRemaining = 10; // ~2 seconds at 200ms tick
        }
        else if (_stutterWindowsRemaining > 0)
        {
            _stutterWindowsRemaining--;
        }
    }

    public OutputPipelineStatus GetStatus() => new(
        _deviceId,
        _label,
        _deviceType,
        Volatile.Read(ref _targetVolume),
        _isMuted,
        _delayMs,
        Math.Round(BufferFillMs, 1),
        Math.Round(TargetFillMs, 1),
        UnderrunCount,
        OverflowCount,
        Math.Round(ResampleRatio, 5),
        _isConnected,
        IsStuttering);

    private static float StepGain(float current, float target, float step)
    {
        if (Math.Abs(target - current) <= step) return target;
        return current < target ? current + step : current - step;
    }
}
