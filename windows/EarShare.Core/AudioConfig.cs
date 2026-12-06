namespace EarShare.Core;

/// <summary>
/// Central audio, synchronization, and Listen Along configuration constants.
/// Keeps all timing, gain, and buffer limits in one place without magic numbers.
/// </summary>
public static class AudioConfig
{
    public const int SampleRateHz = 48_000;
    public const int Channels = 2;

    public const int BaseBufferMs = 60;
    public const int RenderBufferMs = 50;
    public const int MaxRingBufferMs = 1000;

    public const int MinDelayMs = 0;
    public const int MaxDelayMs = 500;
    public const int DelayStepMs = 10;

    public const float DefaultStartVolume = 0.30f;
    public const float MinGain = 0.0f;
    public const float MaxGain = 1.0f;
    public const int VolumeRampMs = 20;

    public const int MaxExtraOutputs = 3;

    public const int TestClickDurationSec = 30;
    public const int TestClickIntervalMs = 1000;
    public const int TestClickLengthMs = 14;
    public const float TestClickAmplitude = 0.15f;
    public const double TestClickFrequencyHz = 1000.0;

    public const double DriftMaxRatioDelta = 0.005; // +/- 0.5%
    public const double DriftProportionalGain = 0.00015;
    public const double DriftErrorDeadbandMs = 2.0;
    public const double FillSmoothingAlpha = 0.15;
    public const int SyncUpdateIntervalMs = 200;

    public const float SilenceThresholdLinear = 0.0001f;
    public const int SilenceDetectDurationMs = 3000;

    public const int StutterUnderrunWindowThreshold = 4;

    public const int ListenAlongFrameMs = 20;
    public const int ListenAlongFrameSamplesPerChannel = SampleRateHz * ListenAlongFrameMs / 1000;
    public const int ListenAlongPcmPayloadBytes = ListenAlongFrameSamplesPerChannel * Channels * 2;
    public const int ListenAlongHeaderBytes = 12;
    public const int ListenAlongFrameBytes = ListenAlongHeaderBytes + ListenAlongPcmPayloadBytes;
    public const int ListenAlongMaxListeners = 3;
    public const int ListenAlongDefaultPort = 47890;
    public const int ListenAlongJitterMinMs = 60;
    public const int ListenAlongJitterMaxMs = 120;

    public static int MsToFrames(double durationMs, int sampleRateHz = SampleRateHz)
        => (int)Math.Round(durationMs * sampleRateHz / 1000.0);

    public static double FramesToMs(int frames, int sampleRateHz = SampleRateHz)
        => frames * 1000.0 / sampleRateHz;

    public static float ClampGain(float gain)
        => Math.Clamp(gain, MinGain, MaxGain);

    public static int ClampDelayMs(int delayMs)
        => Math.Clamp(delayMs, MinDelayMs, MaxDelayMs);
}
