using EarShare.Core;
using EarShare.Core.Interfaces;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarShare.Audio;

/// <summary>
/// Renders 48 kHz stereo float audio to a single Windows output device using WASAPI shared mode.
/// </summary>
public sealed class WasapiOutputSink : IOutputSink
{
    private readonly string _deviceId;
    private readonly object _gate = new();
    private WasapiOut? _wasapiOut;
    private MMDevice? _device;
    private bool _disposed;

    public WasapiOutputSink(string deviceId)
    {
        _deviceId = deviceId;
    }

    public string DeviceId => _deviceId;
    public bool IsRunning { get { lock (_gate) return _wasapiOut is not null; } }
    public event EventHandler<Exception>? OutputStoppedWithError;

    public void Start(Func<float[], int, int> pullStereoFloatSamples)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopLocked();

            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = enumerator.GetDevice(_deviceId);
            SynchronizationContext? prevCtx = SynchronizationContext.Current;
            WasapiOut wasapiOut;
            try
            {
                // Avoid capturing WPF DispatcherSynchronizationContext inside NAudio callbacks.
                SynchronizationContext.SetSynchronizationContext(null);
                wasapiOut = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, latency: AudioConfig.RenderBufferMs);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(prevCtx);
            }
            wasapiOut.PlaybackStopped += OnPlaybackStopped;
            wasapiOut.Init(new PullSampleProvider(pullStereoFloatSamples));
            wasapiOut.Play();

            _device = device;
            _wasapiOut = wasapiOut;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            StopLocked();
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            OutputStoppedWithError?.Invoke(this, e.Exception);
        }
    }

    private void StopLocked()
    {
        WasapiOut? wasapiOut = _wasapiOut;
        MMDevice? device = _device;
        _wasapiOut = null;
        _device = null;

        if (wasapiOut is not null)
        {
            wasapiOut.PlaybackStopped -= OnPlaybackStopped;
            Task stopTask = Task.Run(() =>
            {
                try { wasapiOut.Stop(); } catch { }
                try { wasapiOut.Dispose(); } catch { }
                try { device?.Dispose(); } catch { }
            });
            stopTask.Wait(TimeSpan.FromMilliseconds(750));
            return;
        }

        try { device?.Dispose(); } catch { }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            StopLocked();
        }
    }

    private sealed class PullSampleProvider : ISampleProvider
    {
        private readonly Func<float[], int, int> _pull;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(AudioConfig.SampleRateHz, AudioConfig.Channels);

        public PullSampleProvider(Func<float[], int, int> pull) => _pull = pull;

        public int Read(float[] buffer, int offset, int count)
        {
            if (offset == 0)
            {
                return _pull(buffer, count);
            }

            // NAudio normally calls with offset == 0, but support offset cleanly just in case.
            float[] temp = new float[count];
            int read = _pull(temp, count);
            Array.Copy(temp, 0, buffer, offset, read);
            return read;
        }
    }
}

public sealed class WasapiOutputSinkFactory : IOutputSinkFactory
{
    public IOutputSink CreateSink(string deviceId) => new WasapiOutputSink(deviceId);
}
