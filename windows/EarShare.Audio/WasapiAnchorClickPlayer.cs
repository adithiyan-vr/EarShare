using EarShare.Core;
using EarShare.Core.Audio;
using EarShare.Core.Interfaces;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarShare.Audio;

/// <summary>
/// Plays the calibration test click ONLY on the anchor device so it passes through
/// the exact loopback capture and copy pipelines as normal playback.
/// </summary>
public sealed class WasapiAnchorClickPlayer : IAnchorClickPlayer
{
    private readonly TestClickGenerator _generator = new();
    private readonly object _gate = new();
    private WasapiOut? _wasapiOut;
    private MMDevice? _device;
    private bool _disposed;

    public bool IsPlaying { get { lock (_gate) return _wasapiOut is not null; } }

    public void Start(string anchorDeviceId)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopLocked();

            _generator.Reset();
            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = enumerator.GetDevice(anchorDeviceId);
            SynchronizationContext? prevCtx = SynchronizationContext.Current;
            WasapiOut wasapiOut;
            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                wasapiOut = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, latency: AudioConfig.RenderBufferMs);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(prevCtx);
            }
            wasapiOut.Init(new ClickSampleProvider(_generator, () => Stop()));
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

    private void StopLocked()
    {
        WasapiOut? wasapiOut = _wasapiOut;
        MMDevice? device = _device;
        _wasapiOut = null;
        _device = null;

        if (wasapiOut is not null)
        {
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

    private sealed class ClickSampleProvider : ISampleProvider
    {
        private readonly TestClickGenerator _generator;
        private readonly Action _onCompleted;
        private int _completedNotified;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(AudioConfig.SampleRateHz, AudioConfig.Channels);

        public ClickSampleProvider(TestClickGenerator generator, Action onCompleted)
        {
            _generator = generator;
            _onCompleted = onCompleted;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int filled = offset == 0
                ? _generator.FillStereoFloatSamples(buffer, count)
                : FillOffset(buffer, offset, count);

            if (_generator.IsCompleted && Interlocked.Exchange(ref _completedNotified, 1) == 0)
            {
                ThreadPool.QueueUserWorkItem(_ => _onCompleted());
            }

            return filled;
        }

        private int FillOffset(float[] buffer, int offset, int count)
        {
            float[] temp = new float[count];
            int filled = _generator.FillStereoFloatSamples(temp, count);
            Array.Copy(temp, 0, buffer, offset, filled);
            return filled;
        }
    }
}
