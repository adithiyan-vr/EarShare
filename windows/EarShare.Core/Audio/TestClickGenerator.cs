namespace EarShare.Core.Audio;

/// <summary>
/// Generates a quiet, short calibration click once per second and stops automatically
/// after <see cref="AudioConfig.TestClickDurationSec"/> seconds.
/// Played ONLY on the anchor device so it travels the exact same capture-and-copy path.
/// </summary>
public sealed class TestClickGenerator
{
    private readonly int _intervalFrames = AudioConfig.MsToFrames(AudioConfig.TestClickIntervalMs);
    private readonly int _clickLengthFrames = AudioConfig.MsToFrames(AudioConfig.TestClickLengthMs);
    private readonly int _maxTotalFrames = AudioConfig.TestClickDurationSec * AudioConfig.SampleRateHz;

    private long _frameCursor;
    private bool _completed;

    public bool IsCompleted => _completed;

    public void Reset()
    {
        _frameCursor = 0;
        _completed = false;
    }

    public int FillStereoFloatSamples(float[] destination, int requestedSamples)
    {
        int requestedFrames = requestedSamples / AudioConfig.Channels;
        if (requestedFrames <= 0) return 0;

        for (int i = 0; i < requestedFrames; i++)
        {
            if (_frameCursor >= _maxTotalFrames)
            {
                _completed = true;
                Array.Clear(destination, i * AudioConfig.Channels, (requestedFrames - i) * AudioConfig.Channels);
                return requestedFrames * AudioConfig.Channels;
            }

            int posInPeriod = (int)(_frameCursor % _intervalFrames);
            float sample = 0f;

            if (posInPeriod < _clickLengthFrames)
            {
                double t = posInPeriod / (double)AudioConfig.SampleRateHz;
                // Hann window avoids harsh DC clicks while keeping a sharp transient for ear comparison.
                double window = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * posInPeriod / _clickLengthFrames));
                sample = (float)(Math.Sin(2.0 * Math.PI * AudioConfig.TestClickFrequencyHz * t)
                                 * window
                                 * AudioConfig.TestClickAmplitude);
            }

            int outIdx = i * AudioConfig.Channels;
            destination[outIdx] = sample;
            destination[outIdx + 1] = sample;
            _frameCursor++;
        }

        return requestedFrames * AudioConfig.Channels;
    }
}
