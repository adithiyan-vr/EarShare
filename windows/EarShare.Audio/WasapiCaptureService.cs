using System.Diagnostics;
using System.Runtime.InteropServices;
using EarShare.Core;
using EarShare.Core.Audio;
using EarShare.Core.Interfaces;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarShare.Audio;

/// <summary>
/// Captures the anchor device's shared-mode mix via WASAPI loopback and normalizes
/// it to 48 kHz stereo float before publishing to the fan-out bus.
/// </summary>
public sealed class WasapiCaptureService : ICaptureService
{
    private readonly AudioNormalizer _normalizer = new();
    private readonly object _gate = new();

    private WasapiLoopbackCapture? _capture;
    private MMDevice? _device;
    private float[] _inputScratch = new float[AudioConfig.SampleRateHz * 2 / 10];
    private string? _anchorDeviceId;
    private bool _disposed;

    public bool IsCapturing
    {
        get { lock (_gate) return _capture is not null; }
    }

    public string? AnchorDeviceId
    {
        get { lock (_gate) return _anchorDeviceId; }
    }

    public event EventHandler<AudioCapturedEventArgs>? DataAvailable;
    public event EventHandler<Exception>? CaptureStoppedWithError;

    public void Start(string anchorDeviceId)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopLocked();

            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = enumerator.GetDevice(anchorDeviceId);
            SynchronizationContext? prevCtx = SynchronizationContext.Current;
            WasapiLoopbackCapture capture;
            try
            {
                // Avoid capturing WPF DispatcherSynchronizationContext inside NAudio callbacks.
                SynchronizationContext.SetSynchronizationContext(null);
                capture = new WasapiLoopbackCapture(device);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(prevCtx);
            }
            capture.DataAvailable += OnCaptureDataAvailable;
            capture.RecordingStopped += OnRecordingStopped;

            _device = device;
            _capture = capture;
            _anchorDeviceId = anchorDeviceId;

            capture.StartRecording();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            StopLocked();
        }
    }

    private void OnCaptureDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0) return;

        WasapiLoopbackCapture? capture = _capture;
        if (capture is null) return;

        WaveFormat fmt = capture.WaveFormat;
        int sampleCount = ConvertBytesToFloat(e.Buffer, e.BytesRecorded, fmt);
        if (sampleCount <= 0) return;

        ReadOnlySpan<float> normalized = _normalizer.NormalizeToStereo48k(
            _inputScratch.AsSpan(0, sampleCount),
            fmt.SampleRate,
            fmt.Channels);

        if (normalized.IsEmpty) return;

        long captureTimeUs = Stopwatch.GetTimestamp() * 1_000_000L / Stopwatch.Frequency;
        // Copy normalized span into an exact-sized memory slice? Better: pass array backed by ReadOnlyMemory or reuse?
        // Event listeners consume synchronously inside DataAvailable; expose via pre-sized copy or array?
        // Using a rented/reusable array is safe only if synchronous; here FanOutBus copies into per-sink ring buffers synchronously.
        float[] syncBuffer = GC.AllocateUninitializedArray<float>(normalized.Length);
        normalized.CopyTo(syncBuffer);
        DataAvailable?.Invoke(this, new AudioCapturedEventArgs(syncBuffer, captureTimeUs));
    }

    private int ConvertBytesToFloat(byte[] buffer, int bytesRecorded, WaveFormat fmt)
    {
        if (fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32))
        {
            int floatCount = bytesRecorded / sizeof(float);
            EnsureInputScratch(floatCount);
            MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, floatCount * sizeof(float)))
                .CopyTo(_inputScratch);
            return floatCount;
        }

        if (fmt.BitsPerSample == 16)
        {
            int sampleCount = bytesRecorded / sizeof(short);
            EnsureInputScratch(sampleCount);
            ReadOnlySpan<short> pcm16 = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(0, sampleCount * sizeof(short)));
            for (int i = 0; i < sampleCount; i++)
            {
                _inputScratch[i] = pcm16[i] / 32768f;
            }
            return sampleCount;
        }

        return 0;
    }

    private void EnsureInputScratch(int needed)
    {
        if (_inputScratch.Length < needed)
        {
            _inputScratch = new float[needed];
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            CaptureStoppedWithError?.Invoke(this, e.Exception);
        }
    }

    private void StopLocked()
    {
        WasapiLoopbackCapture? capture = _capture;
        MMDevice? device = _device;
        _capture = null;
        _device = null;
        _anchorDeviceId = null;

        if (capture is not null)
        {
            capture.DataAvailable -= OnCaptureDataAvailable;
            capture.RecordingStopped -= OnRecordingStopped;
            try { capture.StopRecording(); } catch { }
            // Dispose on a bounded wait so a stalled audio driver can never hang Stop().
            Task disposeTask = Task.Run(() =>
            {
                try { capture.Dispose(); } catch { }
                try { device?.Dispose(); } catch { }
            });
            disposeTask.Wait(TimeSpan.FromMilliseconds(750));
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
}
