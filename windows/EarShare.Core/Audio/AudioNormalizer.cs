namespace EarShare.Core.Audio;

/// <summary>
/// Normalizes incoming float PCM frames from any sample rate and channel layout
/// into 48 kHz interleaved stereo float without hot-path allocations.
/// </summary>
public sealed class AudioNormalizer
{
    private float[] _stereoScratch = new float[AudioConfig.SampleRateHz * AudioConfig.Channels / 10];
    private float[] _resampledScratch = new float[AudioConfig.SampleRateHz * AudioConfig.Channels / 10];

    public ReadOnlySpan<float> NormalizeToStereo48k(
        ReadOnlySpan<float> inputSamples,
        int sourceSampleRateHz,
        int sourceChannels)
    {
        if (sourceSampleRateHz <= 0)
            throw new ArgumentOutOfRangeException(nameof(sourceSampleRateHz));
        if (sourceChannels <= 0)
            throw new ArgumentOutOfRangeException(nameof(sourceChannels));

        int sourceFrames = inputSamples.Length / sourceChannels;
        if (sourceFrames == 0)
            return ReadOnlySpan<float>.Empty;

        EnsureCapacity(ref _stereoScratch, sourceFrames * AudioConfig.Channels);
        DownmixOrUpmixToStereo(inputSamples, sourceFrames, sourceChannels, _stereoScratch);

        if (sourceSampleRateHz == AudioConfig.SampleRateHz)
        {
            return _stereoScratch.AsSpan(0, sourceFrames * AudioConfig.Channels);
        }

        int targetFrames = Math.Max(1, (int)Math.Round(sourceFrames * (double)AudioConfig.SampleRateHz / sourceSampleRateHz));
        EnsureCapacity(ref _resampledScratch, targetFrames * AudioConfig.Channels);

        double step = (double)sourceFrames / targetFrames;
        for (int i = 0; i < targetFrames; i++)
        {
            double srcPos = i * step;
            int idx0 = Math.Min((int)srcPos, sourceFrames - 1);
            int idx1 = Math.Min(idx0 + 1, sourceFrames - 1);
            float frac = (float)(srcPos - idx0);

            int s0 = idx0 * 2;
            int s1 = idx1 * 2;
            int d = i * 2;

            _resampledScratch[d] = _stereoScratch[s0] + (_stereoScratch[s1] - _stereoScratch[s0]) * frac;
            _resampledScratch[d + 1] = _stereoScratch[s0 + 1] + (_stereoScratch[s1 + 1] - _stereoScratch[s0 + 1]) * frac;
        }

        return _resampledScratch.AsSpan(0, targetFrames * AudioConfig.Channels);
    }

    private static void DownmixOrUpmixToStereo(
        ReadOnlySpan<float> input,
        int frames,
        int channels,
        float[] stereoOut)
    {
        if (channels == 2)
        {
            input.Slice(0, frames * 2).CopyTo(stereoOut);
            return;
        }

        if (channels == 1)
        {
            for (int i = 0; i < frames; i++)
            {
                float s = input[i];
                stereoOut[i * 2] = s;
                stereoOut[i * 2 + 1] = s;
            }
            return;
        }

        // Standard surround downmix (FL, FR, C, LFE, SL/BL, SR/BR, ...):
        // Fold center (ch 2) evenly into L/R and remaining channels gently.
        for (int i = 0; i < frames; i++)
        {
            int baseIdx = i * channels;
            float left = input[baseIdx];
            float right = input[baseIdx + 1];

            if (channels >= 3)
            {
                float center = input[baseIdx + 2] * 0.7071f;
                left += center;
                right += center;
            }

            if (channels >= 6)
            {
                // Channels 4 and 5 are surrounds in 5.1/7.1 (skip LFE at index 3).
                left += input[baseIdx + 4] * 0.5f;
                right += input[baseIdx + 5] * 0.5f;
            }

            if (channels >= 8)
            {
                left += input[baseIdx + 6] * 0.5f;
                right += input[baseIdx + 7] * 0.5f;
            }

            // Soft-limit only if channels summed past [-1, 1].
            stereoOut[i * 2] = Math.Clamp(left, -1.0f, 1.0f);
            stereoOut[i * 2 + 1] = Math.Clamp(right, -1.0f, 1.0f);
        }
    }

    private static void EnsureCapacity(ref float[] buffer, int neededLength)
    {
        if (buffer.Length < neededLength)
        {
            buffer = new float[neededLength];
        }
    }
}
