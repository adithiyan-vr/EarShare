using EarShare.Core.Models;

namespace EarShare.Core.Interfaces;

public sealed class AudioCapturedEventArgs : EventArgs
{
    public ReadOnlyMemory<float> StereoSamples { get; }
    public long CaptureTimeUs { get; }

    public AudioCapturedEventArgs(ReadOnlyMemory<float> stereoSamples, long captureTimeUs)
    {
        StereoSamples = stereoSamples;
        CaptureTimeUs = captureTimeUs;
    }
}

public interface IDeviceService : IDisposable
{
    IReadOnlyList<AudioDeviceInfo> GetActiveRenderDevices();
    AudioDeviceInfo? GetDefaultRenderDevice();
    event EventHandler? DevicesChanged;
    event EventHandler<AudioDeviceInfo?>? DefaultDeviceChanged;
}

public interface ICaptureService : IDisposable
{
    bool IsCapturing { get; }
    string? AnchorDeviceId { get; }
    event EventHandler<AudioCapturedEventArgs>? DataAvailable;
    event EventHandler<Exception>? CaptureStoppedWithError;
    void Start(string anchorDeviceId);
    void Stop();
}

/// <summary>
/// Plays audio on the anchor device only (used exclusively for the calibration test click).
/// </summary>
public interface IAnchorClickPlayer : IDisposable
{
    bool IsPlaying { get; }
    void Start(string anchorDeviceId);
    void Stop();
}

public interface IOutputSink : IDisposable
{
    string DeviceId { get; }
    bool IsRunning { get; }
    event EventHandler<Exception>? OutputStoppedWithError;
    void Start(Func<float[], int, int> pullStereoFloatSamples);
    void Stop();
}

public interface IOutputSinkFactory
{
    IOutputSink CreateSink(string deviceId);
}

public interface IProfileStore
{
    ProfilesDocument Load();
    void Save(ProfilesDocument document);
    DeviceProfile? GetProfile(string deviceId);
    void SaveDeviceProfile(string deviceId, DeviceProfile profile);
}

public interface IListenAlongHost : IDisposable
{
    bool IsRunning { get; }
    string? JoinUrl { get; }
    string? SessionToken { get; }
    IReadOnlyList<ListenerRequest> PendingRequests { get; }
    IReadOnlyList<ConnectedListener> ConnectedListeners { get; }
    event EventHandler? StateChanged;
    void Start(string hostDisplayName, int port = AudioConfig.ListenAlongDefaultPort);
    void Stop();
    void ApproveListener(string listenerId);
    void DenyListener(string listenerId);
    void RemoveListener(string listenerId);
    void PushStereoFloatSamples(ReadOnlySpan<float> interleavedStereoSamples, long captureTimeUs);
}
