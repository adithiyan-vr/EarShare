using EarShare.Core.Audio;
using EarShare.Core.Interfaces;
using EarShare.Core.Models;

namespace EarShare.Core.Session;

/// <summary>
/// Central state machine coordinating capture, fan-out, per-output pipelines,
/// device disconnect/reconnect recovery, drift sync, test click, and Listen Along.
/// </summary>
public sealed class SharingSession : IDisposable
{
    private readonly IDeviceService _deviceService;
    private readonly ICaptureService _captureService;
    private readonly IOutputSinkFactory _sinkFactory;
    private readonly IAnchorClickPlayer _clickPlayer;
    private readonly IProfileStore _profileStore;
    private readonly IListenAlongHost? _listenAlongHost;
    private readonly FanOutBus _fanOutBus = new();

    private readonly object _gate = new();
    private readonly List<OutputPipelineEntry> _entries = [];
    private readonly List<string> _selectedDeviceIds = [];

    private SessionState _state = SessionState.Idle;
    private AudioDeviceInfo? _anchorDevice;
    private string? _lastDisconnectedDeviceName;
    private string? _lastError;
    private bool _isTestClickActive;
    private bool _isSilentCapture;
    private long _lastNonSilentTicks;
    private Timer? _syncTimer;
    private Timer? _clickTimeoutTimer;
    private bool _disposed;

    public SharingSession(
        IDeviceService deviceService,
        ICaptureService captureService,
        IOutputSinkFactory sinkFactory,
        IAnchorClickPlayer clickPlayer,
        IProfileStore profileStore,
        IListenAlongHost? listenAlongHost = null)
    {
        _deviceService = deviceService;
        _captureService = captureService;
        _sinkFactory = sinkFactory;
        _clickPlayer = clickPlayer;
        _profileStore = profileStore;
        _listenAlongHost = listenAlongHost;

        _deviceService.DevicesChanged += OnDevicesChanged;
        _deviceService.DefaultDeviceChanged += OnDefaultDeviceChanged;
        _captureService.DataAvailable += OnAudioCaptured;
        _captureService.CaptureStoppedWithError += OnCaptureStoppedWithError;
    }

    public event EventHandler<SessionSnapshot>? SnapshotChanged;

    public SessionState State
    {
        get { lock (_gate) return _state; }
    }

    public SessionSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return BuildSnapshotLocked();
        }
    }

    public void Start(IReadOnlyList<string> selectedOutputDeviceIds)
    {
        SessionSnapshot snapshot;
        AudioDeviceInfo? anchor;
        List<AudioDeviceInfo> targets;

        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SharingSession));
            if (_state != SessionState.Idle) return;

            _lastError = null;
            _lastDisconnectedDeviceName = null;
            _isSilentCapture = false;
            _lastNonSilentTicks = Environment.TickCount64;

            anchor = _deviceService.GetDefaultRenderDevice();
            if (anchor is null)
            {
                _lastError = "No active main output device found.";
                snapshot = BuildSnapshotLocked();
                goto Emit;
            }

            IReadOnlyList<AudioDeviceInfo> allDevices = _deviceService.GetActiveRenderDevices();
            targets = selectedOutputDeviceIds
                .Distinct(StringComparer.Ordinal)
                .Where(id => !string.Equals(id, anchor.Id, StringComparison.Ordinal))
                .Take(AudioConfig.MaxExtraOutputs)
                .Select(id => allDevices.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.Ordinal)))
                .Where(d => d is not null)
                .Cast<AudioDeviceInfo>()
                .ToList();

            bool listenAlongActive = _listenAlongHost is { IsRunning: true };
            if (targets.Count == 0 && !listenAlongActive)
            {
                _lastError = "Connect a second pair of earphones (or turn on Listen Along) to start sharing.";
                snapshot = BuildSnapshotLocked();
                goto Emit;
            }

            _state = SessionState.Starting;
            _anchorDevice = anchor;
            _selectedDeviceIds.Clear();
            _selectedDeviceIds.AddRange(targets.Select(t => t.Id));

            try
            {
                StartPipelinesLocked(anchor, targets);
                _captureService.Start(anchor.Id);
                _syncTimer = new Timer(_ => OnSyncTick(), null, AudioConfig.SyncUpdateIntervalMs, AudioConfig.SyncUpdateIntervalMs);
                _state = SessionState.Sharing;
                snapshot = BuildSnapshotLocked();
            }
            catch (Exception ex)
            {
                StopResources resources = DetachResourcesLocked();
                _state = SessionState.Idle;
                _lastError = $"Could not start sharing: {ex.Message}";
                snapshot = BuildSnapshotLocked();
                StopResourcesOutsideLock(resources);
            }
        }

    Emit:
        SnapshotChanged?.Invoke(this, snapshot);
    }

    public void Stop()
    {
        SessionSnapshot snapshot;
        StopResources resources;
        lock (_gate)
        {
            if (_state == SessionState.Idle) return;
            resources = DetachResourcesLocked();
            _state = SessionState.Idle;
            _lastDisconnectedDeviceName = null;
            _isSilentCapture = false;
            snapshot = BuildSnapshotLocked();
        }

        // Stop hardware capture/render streams outside _gate to avoid any lock deadlock with audio callbacks.
        StopResourcesOutsideLock(resources);
        SnapshotChanged?.Invoke(this, snapshot);
    }

    public void SetOutputVolume(string deviceId, float volume)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            OutputPipelineEntry? entry = _entries.FirstOrDefault(e => string.Equals(e.Pipeline.DeviceId, deviceId, StringComparison.Ordinal));
            if (entry is null) return;

            float clamped = AudioConfig.ClampGain(volume);
            entry.Pipeline.Volume = clamped;
            SaveEntryProfileLocked(entry);
            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    public void SetOutputMuted(string deviceId, bool isMuted)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            OutputPipelineEntry? entry = _entries.FirstOrDefault(e => string.Equals(e.Pipeline.DeviceId, deviceId, StringComparison.Ordinal));
            if (entry is null) return;

            entry.Pipeline.IsMuted = isMuted;
            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    public void SetOutputDelay(string deviceId, int delayMs, bool persistProfile = false)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            OutputPipelineEntry? entry = _entries.FirstOrDefault(e => string.Equals(e.Pipeline.DeviceId, deviceId, StringComparison.Ordinal));
            if (entry is null) return;

            int clamped = AudioConfig.ClampDelayMs(delayMs);
            if (_state is SessionState.Sharing or SessionState.Degraded)
            {
                entry.Pipeline.ApplyDelayImmediately(clamped);
            }
            else
            {
                entry.Pipeline.DelayMs = clamped;
            }

            if (persistProfile)
            {
                SaveEntryProfileLocked(entry);
            }

            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    public void SaveOutputProfile(string deviceId)
    {
        lock (_gate)
        {
            OutputPipelineEntry? entry = _entries.FirstOrDefault(e => string.Equals(e.Pipeline.DeviceId, deviceId, StringComparison.Ordinal));
            if (entry is not null)
            {
                SaveEntryProfileLocked(entry);
            }
        }
    }

    public void StartTestClick()
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (_state is not (SessionState.Sharing or SessionState.Degraded)) return;
            AudioDeviceInfo? anchor = _anchorDevice ?? _deviceService.GetDefaultRenderDevice();
            if (anchor is null) return;

            _clickPlayer.Start(anchor.Id);
            _isTestClickActive = true;
            _clickTimeoutTimer?.Dispose();
            _clickTimeoutTimer = new Timer(_ => StopTestClick(), null, TimeSpan.FromSeconds(AudioConfig.TestClickDurationSec), Timeout.InfiniteTimeSpan);
            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    public void StopTestClick()
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (!_isTestClickActive) return;
            _clickTimeoutTimer?.Dispose();
            _clickTimeoutTimer = null;
            _clickPlayer.Stop();
            _isTestClickActive = false;
            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    private void OnAudioCaptured(object? sender, AudioCapturedEventArgs e)
    {
        ReadOnlySpan<float> samples = e.StereoSamples.Span;
        _fanOutBus.Publish(samples, e.CaptureTimeUs);

        // Track non-silent activity without locking on every sample.
        if (HasAudibleEnergy(samples))
        {
            Volatile.Write(ref _lastNonSilentTicks, Environment.TickCount64);
            if (_isSilentCapture)
            {
                _isSilentCapture = false;
            }
        }
    }

    private void OnSyncTick()
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (_state is not (SessionState.Sharing or SessionState.Degraded)) return;

            foreach (OutputPipelineEntry entry in _entries)
            {
                entry.Pipeline.UpdateSync();
            }

            long silentElapsedMs = Environment.TickCount64 - Volatile.Read(ref _lastNonSilentTicks);
            _isSilentCapture = silentElapsedMs >= AudioConfig.SilenceDetectDurationMs;

            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (_state is not (SessionState.Sharing or SessionState.Degraded)) return;

            IReadOnlyList<AudioDeviceInfo> activeDevices = _deviceService.GetActiveRenderDevices();
            var activeMap = activeDevices.ToDictionary(d => d.Id, StringComparer.Ordinal);
            bool changed = false;

            foreach (OutputPipelineEntry entry in _entries)
            {
                string id = entry.Pipeline.DeviceId;
                bool existsNow = activeMap.TryGetValue(id, out AudioDeviceInfo? info);

                if (entry.Pipeline.IsConnected && !existsNow)
                {
                    MarkEntryDisconnectedLocked(entry);
                    changed = true;
                }
                else if (!entry.Pipeline.IsConnected && existsNow && info is not null)
                {
                    ReconnectEntryLocked(entry, info);
                    changed = true;
                }
            }

            if (changed)
            {
                UpdateSessionDegradedStateLocked();
                snapshot = BuildSnapshotLocked();
            }
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    private void OnDefaultDeviceChanged(object? sender, AudioDeviceInfo? newAnchor)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (_state is not (SessionState.Sharing or SessionState.Degraded)) return;
            if (newAnchor is not null && string.Equals(newAnchor.Id, _anchorDevice?.Id, StringComparison.Ordinal)) return;

            _state = SessionState.Restarting;
            StopStreamsOnlyLocked();

            if (newAnchor is null)
            {
                StopInternalLocked();
                _state = SessionState.Idle;
                _lastError = "Main output device was removed.";
                snapshot = BuildSnapshotLocked();
                goto Emit;
            }

            _anchorDevice = newAnchor;
            IReadOnlyList<AudioDeviceInfo> activeDevices = _deviceService.GetActiveRenderDevices();
            List<AudioDeviceInfo> targets = _selectedDeviceIds
                .Where(id => !string.Equals(id, newAnchor.Id, StringComparison.Ordinal))
                .Select(id => activeDevices.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.Ordinal)))
                .Where(d => d is not null)
                .Cast<AudioDeviceInfo>()
                .ToList();

            if (targets.Count == 0 && _listenAlongHost is not { IsRunning: true })
            {
                StopInternalLocked();
                _state = SessionState.Idle;
                _lastError = "Connect a second pair of earphones to start sharing.";
                snapshot = BuildSnapshotLocked();
                goto Emit;
            }

            try
            {
                StartPipelinesLocked(newAnchor, targets);
                _captureService.Start(newAnchor.Id);
                _state = SessionState.Sharing;
            }
            catch (Exception ex)
            {
                StopInternalLocked();
                _state = SessionState.Idle;
                _lastError = $"Could not restart on new main output: {ex.Message}";
            }

            snapshot = BuildSnapshotLocked();
        }

    Emit:
        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    private void OnCaptureStoppedWithError(object? sender, Exception ex)
    {
        SessionSnapshot snapshot;
        lock (_gate)
        {
            if (_state == SessionState.Idle) return;
            StopInternalLocked();
            _state = SessionState.Idle;
            _lastError = $"Capture stopped: {ex.Message}";
            snapshot = BuildSnapshotLocked();
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    private void StartPipelinesLocked(AudioDeviceInfo anchor, List<AudioDeviceInfo> targets)
    {
        ProfilesDocument profiles = _profileStore.Load();
        _entries.Clear();

        foreach (AudioDeviceInfo target in targets)
        {
            OutputPipelineConfig config = CreatePipelineConfig(target, anchor.Id, profiles);
            var pipeline = new OutputPipeline(config);
            IOutputSink sink = _sinkFactory.CreateSink(target.Id);
            var entry = new OutputPipelineEntry(pipeline, sink);
            sink.OutputStoppedWithError += (_, _) => HandleSinkStopped(target.Id);
            sink.Start(pipeline.PullRenderSamples);
            _entries.Add(entry);
        }

        _fanOutBus.Configure(anchor.Id, _entries.Select(e => e.Pipeline).ToList(), _listenAlongHost);
    }

    private void HandleSinkStopped(string deviceId)
    {
        SessionSnapshot? snapshot = null;
        lock (_gate)
        {
            if (_state is not (SessionState.Sharing or SessionState.Degraded)) return;
            OutputPipelineEntry? entry = _entries.FirstOrDefault(e => string.Equals(e.Pipeline.DeviceId, deviceId, StringComparison.Ordinal));
            if (entry is null || !entry.Pipeline.IsConnected) return;

            MarkEntryDisconnectedLocked(entry);
            UpdateSessionDegradedStateLocked();
            snapshot = BuildSnapshotLocked();
        }

        if (snapshot is not null) SnapshotChanged?.Invoke(this, snapshot);
    }

    private void MarkEntryDisconnectedLocked(OutputPipelineEntry entry)
    {
        entry.Pipeline.IsConnected = false;
        _lastDisconnectedDeviceName = entry.Pipeline.Label;
        try { entry.Sink?.Stop(); } catch { /* ignore on disconnect */ }
        try { entry.Sink?.Dispose(); } catch { /* ignore on disconnect */ }
        entry.Sink = null;
    }

    private void ReconnectEntryLocked(OutputPipelineEntry entry, AudioDeviceInfo info)
    {
        // Hearing safety: restore at saved volume (never louder than saved, default 30% if no profile).
        DeviceProfile? profile = _profileStore.GetProfile(info.Id);
        float restoredVolume = profile is not null
            ? Math.Min(AudioConfig.ClampGain(profile.Volume), AudioConfig.ClampGain(entry.Pipeline.Volume))
            : AudioConfig.DefaultStartVolume;

        entry.Pipeline.Label = info.FriendlyName;
        entry.Pipeline.Volume = restoredVolume;
        entry.Pipeline.Reset();

        try
        {
            IOutputSink sink = _sinkFactory.CreateSink(info.Id);
            sink.OutputStoppedWithError += (_, _) => HandleSinkStopped(info.Id);
            sink.Start(entry.Pipeline.PullRenderSamples);
            entry.Sink = sink;
            entry.Pipeline.IsConnected = true;
        }
        catch
        {
            entry.Pipeline.IsConnected = false;
        }
    }

    private void UpdateSessionDegradedStateLocked()
    {
        bool anyDisconnected = _entries.Any(e => !e.Pipeline.IsConnected);
        _state = anyDisconnected ? SessionState.Degraded : SessionState.Sharing;
        if (!anyDisconnected)
        {
            _lastDisconnectedDeviceName = null;
        }
    }

    private static OutputPipelineConfig CreatePipelineConfig(
        AudioDeviceInfo target,
        string anchorId,
        ProfilesDocument profiles)
    {
        if (profiles.Devices.TryGetValue(target.Id, out DeviceProfile? saved))
        {
            int delayMs = string.Equals(saved.DelayMeasuredAgainst, anchorId, StringComparison.Ordinal)
                ? AudioConfig.ClampDelayMs(saved.DelayMs)
                : 0;

            return new OutputPipelineConfig(
                target.Id,
                target.FriendlyName,
                target.DeviceType,
                AudioConfig.ClampGain(saved.Volume),
                IsMuted: false,
                DelayMs: delayMs);
        }

        // Hearing safety (RULES.md / DESIGN.md): new outputs always start at 30% volume.
        return new OutputPipelineConfig(
            target.Id,
            target.FriendlyName,
            target.DeviceType,
            AudioConfig.DefaultStartVolume,
            IsMuted: false,
            DelayMs: 0);
    }

    private void SaveEntryProfileLocked(OutputPipelineEntry entry)
    {
        _profileStore.SaveDeviceProfile(entry.Pipeline.DeviceId, new DeviceProfile
        {
            Label = entry.Pipeline.Label,
            Volume = entry.Pipeline.Volume,
            DelayMs = entry.Pipeline.DelayMs,
            DelayMeasuredAgainst = _anchorDevice?.Id
        });
    }

    private StopResources DetachResourcesLocked()
    {
        var resources = new StopResources(
            _syncTimer,
            _clickTimeoutTimer,
            _isTestClickActive,
            _entries.ToArray());

        _syncTimer = null;
        _clickTimeoutTimer = null;
        _isTestClickActive = false;
        _entries.Clear();
        _anchorDevice = null;
        _fanOutBus.Clear();
        return resources;
    }

    private void StopResourcesOutsideLock(StopResources resources)
    {
        try { resources.SyncTimer?.Dispose(); } catch { }
        try { resources.ClickTimer?.Dispose(); } catch { }
        if (resources.WasClickActive)
        {
            try { _clickPlayer.Stop(); } catch { }
        }

        try { _captureService.Stop(); } catch { }

        foreach (OutputPipelineEntry entry in resources.Entries)
        {
            try { entry.Sink?.Stop(); } catch { }
            try { entry.Sink?.Dispose(); } catch { }
            entry.Sink = null;
        }
    }

    private void StopStreamsOnlyLocked()
    {
        _clickTimeoutTimer?.Dispose();
        _clickTimeoutTimer = null;
        if (_isTestClickActive)
        {
            try { _clickPlayer.Stop(); } catch { }
            _isTestClickActive = false;
        }

        _fanOutBus.Clear();
        try { _captureService.Stop(); } catch { }

        foreach (OutputPipelineEntry entry in _entries)
        {
            try { entry.Sink?.Stop(); } catch { }
            try { entry.Sink?.Dispose(); } catch { }
            entry.Sink = null;
        }

        _entries.Clear();
    }

    private void StopInternalLocked()
    {
        _syncTimer?.Dispose();
        _syncTimer = null;
        StopStreamsOnlyLocked();
        _anchorDevice = null;
    }

    private SessionSnapshot BuildSnapshotLocked()
    {
        AudioDeviceInfo? anchor = _anchorDevice ?? _deviceService.GetDefaultRenderDevice();
        var outputs = _entries.Select(e => e.Pipeline.GetStatus()).ToList();

        int connectedLocalCount = outputs.Count(o => o.IsConnected);
        int listenerCount = _listenAlongHost?.ConnectedListeners.Count ?? 0;
        string statusText = _state switch
        {
            SessionState.Idle => "Ready to share",
            SessionState.Starting => "Starting sharing...",
            SessionState.Sharing when connectedLocalCount == 0 && _listenAlongHost is { IsRunning: true }
                => $"Listen Along active ({listenerCount} of {AudioConfig.ListenAlongMaxListeners} phone{(listenerCount == 1 ? "" : "s")})",
            SessionState.Sharing => $"Sharing to {connectedLocalCount} extra output{(connectedLocalCount == 1 ? "" : "s")}",
            SessionState.Degraded => "One device disconnected",
            SessionState.Restarting => "Switching main output...",
            _ => "Ready"
        };

        string? warning = null;
        string? warningAction = null;

        if (!string.IsNullOrEmpty(_lastError))
        {
            warning = _lastError;
        }
        else if (_state == SessionState.Degraded && !string.IsNullOrEmpty(_lastDisconnectedDeviceName))
        {
            warning = $"{_lastDisconnectedDeviceName} disconnected. The others are still playing.";
        }
        else if (outputs.Any(o => o.IsStuttering))
        {
            warning = "The Bluetooth connection is struggling. Move closer or use one wired device.";
            warningAction = "Dismiss";
        }
        else if (_state == SessionState.Sharing && _isSilentCapture)
        {
            warning = "No audio detected. Some protected apps cannot be shared.";
            warningAction = "Help";
        }
        else if (anchor is { DeviceType: AudioDeviceType.Wired } && outputs.Any(o => o.DeviceType == AudioDeviceType.Bluetooth))
        {
            warning = "For better sync, make the Bluetooth device your main output.";
            warningAction = "Open Sound settings";
        }

        return new SessionSnapshot(
            _state,
            anchor,
            outputs,
            statusText,
            warning,
            warningAction,
            _isTestClickActive,
            _isSilentCapture);
    }

    private static bool HasAudibleEnergy(ReadOnlySpan<float> samples)
    {
        int step = Math.Max(1, samples.Length / 64);
        for (int i = 0; i < samples.Length; i += step)
        {
            if (Math.Abs(samples[i]) > AudioConfig.SilenceThresholdLinear)
                return true;
        }
        return false;
    }

    public void Dispose()
    {
        StopResources resources;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            resources = DetachResourcesLocked();
            _state = SessionState.Idle;
        }

        StopResourcesOutsideLock(resources);

        _deviceService.DevicesChanged -= OnDevicesChanged;
        _deviceService.DefaultDeviceChanged -= OnDefaultDeviceChanged;
        _captureService.DataAvailable -= OnAudioCaptured;
        _captureService.CaptureStoppedWithError -= OnCaptureStoppedWithError;
    }

    private readonly record struct StopResources(
        Timer? SyncTimer,
        Timer? ClickTimer,
        bool WasClickActive,
        OutputPipelineEntry[] Entries);

    private sealed class OutputPipelineEntry
    {
        public OutputPipeline Pipeline { get; }
        public IOutputSink? Sink { get; set; }

        public OutputPipelineEntry(OutputPipeline pipeline, IOutputSink sink)
        {
            Pipeline = pipeline;
            Sink = sink;
        }
    }
}
