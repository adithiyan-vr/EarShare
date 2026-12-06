using EarShare.Core.Interfaces;

namespace EarShare.Core.Audio;

/// <summary>
/// Copies normalized captured audio to active extra output pipelines and Listen Along.
/// Guarantees captured audio is never sent back to the anchor device.
/// </summary>
public sealed class FanOutBus
{
    private readonly object _gate = new();
    private OutputPipeline[] _pipelinesSnapshot = [];
    private string? _anchorDeviceId;
    private IListenAlongHost? _listenAlongHost;

    public void Configure(string anchorDeviceId, IReadOnlyList<OutputPipeline> pipelines, IListenAlongHost? listenAlongHost)
    {
        lock (_gate)
        {
            _anchorDeviceId = anchorDeviceId;
            _listenAlongHost = listenAlongHost;

            // Safety rule (RULES.md): never send captured audio back to the anchor.
            _pipelinesSnapshot = pipelines
                .Where(p => !string.Equals(p.DeviceId, anchorDeviceId, StringComparison.Ordinal))
                .ToArray();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _anchorDeviceId = null;
            _pipelinesSnapshot = [];
        }
    }

    /// <summary>
    /// Hot-path fan-out called from capture callback. Uses immutable array snapshot so no locks are held during copy.
    /// </summary>
    public void Publish(ReadOnlySpan<float> stereo48kSamples, long captureTimeUs)
    {
        if (stereo48kSamples.IsEmpty) return;

        OutputPipeline[] targets = Volatile.Read(ref _pipelinesSnapshot);
        string? anchorId = Volatile.Read(ref _anchorDeviceId);

        for (int i = 0; i < targets.Length; i++)
        {
            OutputPipeline pipeline = targets[i];
            if (!pipeline.IsConnected) continue;
            if (string.Equals(pipeline.DeviceId, anchorId, StringComparison.Ordinal)) continue;

            pipeline.PushCapturedSamples(stereo48kSamples);
        }

        IListenAlongHost? host = Volatile.Read(ref _listenAlongHost);
        if (host is { IsRunning: true })
        {
            host.PushStereoFloatSamples(stereo48kSamples, captureTimeUs);
        }
    }
}
