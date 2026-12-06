using System.Buffers.Binary;
using System.Net.Http;
using System.Net.WebSockets;
using EarShare.Core;
using EarShare.Core.Interfaces;
using EarShare.Core.Models;
using EarShare.Core.Qr;
using EarShare.Core.Session;
using EarShare.ListenAlong;
using Xunit;

namespace EarShare.Tests;

public sealed class SharingSessionTests
{
    private static AudioDeviceInfo AnchorBt => new("anchor-bt", "My Bluetooth Buds", AudioDeviceType.Bluetooth, IsDefault: true, IsActive: true);
    private static AudioDeviceInfo AnchorWired => new("anchor-wired", "Laptop Jack", AudioDeviceType.Wired, IsDefault: true, IsActive: true);
    private static AudioDeviceInfo WiredExtra => new("extra-wired", "Wired Headphones", AudioDeviceType.Wired, IsDefault: false, IsActive: true);
    private static AudioDeviceInfo UsbExtra => new("extra-usb", "USB Headset", AudioDeviceType.Usb, IsDefault: false, IsActive: true);

    [Fact]
    public void Start_NeverRoutesToAnchor_AndStartsNewOutputsAt30Percent()
    {
        var devices = new FakeDeviceService(AnchorBt, [AnchorBt, WiredExtra]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json"));

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        // Deliberately pass anchor ID too — session must filter it out.
        session.Start([AnchorBt.Id, WiredExtra.Id]);

        Assert.Equal(SessionState.Sharing, session.State);
        Assert.Equal(AnchorBt.Id, capture.AnchorDeviceId);
        Assert.Single(sinkFactory.CreatedSinks);
        Assert.Equal(WiredExtra.Id, sinkFactory.CreatedSinks[0].DeviceId);

        SessionSnapshot snap = session.GetSnapshot();
        Assert.Single(snap.Outputs);
        Assert.Equal(AudioConfig.DefaultStartVolume, snap.Outputs[0].Volume, precision: 2);
    }

    [Fact]
    public void DisconnectAndReconnect_MovesToDegradedAndRestoresAtSavedVolume()
    {
        string profilePath = Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json");
        var devices = new FakeDeviceService(AnchorBt, [AnchorBt, WiredExtra, UsbExtra]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(profilePath);

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        session.Start([WiredExtra.Id, UsbExtra.Id]);
        session.SetOutputVolume(WiredExtra.Id, 0.45f);

        // Wired disconnects
        devices.SetDevices(AnchorBt, [AnchorBt, UsbExtra]);
        Assert.Equal(SessionState.Degraded, session.State);
        SessionSnapshot degraded = session.GetSnapshot();
        Assert.Contains("disconnected", degraded.WarningMessage, StringComparison.OrdinalIgnoreCase);

        // Wired reconnects -> returns at saved 0.45 volume, never louder
        devices.SetDevices(AnchorBt, [AnchorBt, WiredExtra, UsbExtra]);
        Assert.Equal(SessionState.Sharing, session.State);
        OutputPipelineStatus? wiredStatus = session.GetSnapshot().Outputs.FirstOrDefault(o => o.DeviceId == WiredExtra.Id);
        Assert.NotNull(wiredStatus);
        Assert.True(wiredStatus.IsConnected);
        Assert.Equal(0.45f, wiredStatus.Volume, precision: 2);
    }

    [Fact]
    public void WiredAnchorWithBluetoothExtra_EmitsSyncSuggestion()
    {
        var btExtra = new AudioDeviceInfo("bt-2", "Friend Buds", AudioDeviceType.Bluetooth, false, true);
        var devices = new FakeDeviceService(AnchorWired, [AnchorWired, btExtra]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json"));

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        session.Start([btExtra.Id]);

        SessionSnapshot snap = session.GetSnapshot();
        Assert.Contains("make the Bluetooth device your main output", snap.WarningMessage);
    }

    [Fact]
    public void TestClick_PlaysOnlyOnAnchor()
    {
        var devices = new FakeDeviceService(AnchorBt, [AnchorBt, WiredExtra]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json"));

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        session.Start([WiredExtra.Id]);
        session.StartTestClick();

        Assert.True(click.IsPlaying);
        Assert.Equal(AnchorBt.Id, click.LastAnchorId);
    }

    [Fact]
    public void ProfileStore_OnlyAppliesDelayMeasuredAgainstSameAnchor()
    {
        string path = Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json");
        var store = new ProfileStore(path);
        store.SaveDeviceProfile(WiredExtra.Id, new DeviceProfile
        {
            Label = "Wired",
            Volume = 0.6f,
            DelayMs = 150,
            DelayMeasuredAgainst = "some-other-anchor"
        });

        var devices = new FakeDeviceService(AnchorBt, [AnchorBt, WiredExtra]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        session.Start([WiredExtra.Id]);

        OutputPipelineStatus status = session.GetSnapshot().Outputs[0];
        Assert.Equal(0.6f, status.Volume, precision: 2);
        Assert.Equal(0, status.DelayMs);
    }

    [Fact]
    public void ProfileStore_PersistsSelectedThemeId()
    {
        string path = Path.Combine(Path.GetTempPath(), $"earshare-theme-{Guid.NewGuid():N}.json");
        var store = new ProfileStore(path);
        var doc = store.Load();
        doc.ThemeId = "midnight-emerald";
        store.Save(doc);

        ProfilesDocument reloaded = store.Load();
        Assert.Equal("midnight-emerald", reloaded.ThemeId);
    }

    [Fact]
    public void ListenAlongOnly_StartsCaptureWithZeroLocalOutputsAndForwardsSamples()
    {
        var devices = new FakeDeviceService(AnchorBt, [AnchorBt]);
        var capture = new FakeCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(Path.Combine(Path.GetTempPath(), $"earshare-la-{Guid.NewGuid():N}.json"));
        var listenAlong = new FakeListenAlongHost { IsRunning = true };

        using var session = new SharingSession(devices, capture, sinkFactory, click, store, listenAlong);
        session.Start([]);

        Assert.Equal(SessionState.Sharing, session.State);
        Assert.True(capture.IsCapturing);
        Assert.Empty(sinkFactory.CreatedSinks);

        capture.PushFake([0.25f, -0.25f, 0.5f, -0.5f], 999L);
        Assert.Equal(4, listenAlong.SamplesReceived);
    }

    private sealed class FakeListenAlongHost : IListenAlongHost
    {
        public bool IsRunning { get; set; }
        public string? JoinUrl => "http://127.0.0.1:47890/join?t=test";
        public string? SessionToken => "test";
        public IReadOnlyList<ListenerRequest> PendingRequests => [];
        public IReadOnlyList<ConnectedListener> ConnectedListeners => [];
        public int SamplesReceived { get; private set; }
        public event EventHandler? StateChanged { add {} remove {} }
        public void Start(string hostDisplayName, int port = AudioConfig.ListenAlongDefaultPort) => IsRunning = true;
        public void Stop() => IsRunning = false;
        public void ApproveListener(string listenerId) { }
        public void DenyListener(string listenerId) { }
        public void RemoveListener(string listenerId) { }
        public void PushStereoFloatSamples(ReadOnlySpan<float> interleavedStereoSamples, long captureTimeUs)
            => SamplesReceived += interleavedStereoSamples.Length;
        public void Dispose() { }
    }

    [Fact]
    public async Task Stop_DoesNotDeadlockWhenCaptureRaisesEventDuringStop()
    {
        var devices = new FakeDeviceService(AnchorBt, [AnchorBt, WiredExtra]);
        var capture = new CallbackOnStopCaptureService();
        var sinkFactory = new FakeSinkFactory();
        var click = new FakeAnchorClickPlayer();
        var store = new ProfileStore(Path.Combine(Path.GetTempPath(), $"earshare-test-{Guid.NewGuid():N}.json"));

        using var session = new SharingSession(devices, capture, sinkFactory, click, store);
        session.Start([WiredExtra.Id]);
        Assert.Equal(SessionState.Sharing, session.State);

        Task stopTask = Task.Run(() => session.Stop());
        Task finished = await Task.WhenAny(stopTask, Task.Delay(3000));
        Assert.Same(stopTask, finished);
        await stopTask;
        Assert.Equal(SessionState.Idle, session.State);
    }

    private sealed class CallbackOnStopCaptureService : ICaptureService
    {
        public bool IsCapturing { get; private set; }
        public string? AnchorDeviceId { get; private set; }
        public event EventHandler<AudioCapturedEventArgs>? DataAvailable { add {} remove {} }
        public event EventHandler<Exception>? CaptureStoppedWithError;

        public void Start(string anchorDeviceId)
        {
            IsCapturing = true;
            AnchorDeviceId = anchorDeviceId;
        }

        public void Stop()
        {
            IsCapturing = false;
            AnchorDeviceId = null;
            // Simulate NAudio firing an error event from another thread while Stop() is running.
            Task.Run(() => CaptureStoppedWithError?.Invoke(this, new InvalidOperationException("Stopped"))).Wait();
        }

        public void Dispose() => Stop();
    }

    private sealed class FakeDeviceService : IDeviceService
    {
        private AudioDeviceInfo? _default;
        private List<AudioDeviceInfo> _devices;

        public FakeDeviceService(AudioDeviceInfo? def, IEnumerable<AudioDeviceInfo> devices)
        {
            _default = def;
            _devices = devices.ToList();
        }

        public event EventHandler? DevicesChanged;
        public event EventHandler<AudioDeviceInfo?>? DefaultDeviceChanged;

        public IReadOnlyList<AudioDeviceInfo> GetActiveRenderDevices() => _devices;
        public AudioDeviceInfo? GetDefaultRenderDevice() => _default;

        public void SetDevices(AudioDeviceInfo? def, IEnumerable<AudioDeviceInfo> devices)
        {
            bool defaultChanged = !string.Equals(_default?.Id, def?.Id, StringComparison.Ordinal);
            _default = def;
            _devices = devices.ToList();
            DevicesChanged?.Invoke(this, EventArgs.Empty);
            if (defaultChanged) DefaultDeviceChanged?.Invoke(this, _default);
        }

        public void Dispose() { }
    }

    private sealed class FakeCaptureService : ICaptureService
    {
        public bool IsCapturing { get; private set; }
        public string? AnchorDeviceId { get; private set; }
        public event EventHandler<AudioCapturedEventArgs>? DataAvailable;
        public event EventHandler<Exception>? CaptureStoppedWithError;

        public void SimulateError(Exception ex) => CaptureStoppedWithError?.Invoke(this, ex);

        public void Start(string anchorDeviceId)
        {
            IsCapturing = true;
            AnchorDeviceId = anchorDeviceId;
        }

        public void Stop()
        {
            IsCapturing = false;
            AnchorDeviceId = null;
        }

        public void PushFake(float[] samples, long timeUs)
            => DataAvailable?.Invoke(this, new AudioCapturedEventArgs(samples, timeUs));

        public void Dispose() => Stop();
    }

    private sealed class FakeSinkFactory : IOutputSinkFactory
    {
        public List<FakeSink> CreatedSinks { get; } = [];
        public IOutputSink CreateSink(string deviceId)
        {
            var sink = new FakeSink(deviceId);
            CreatedSinks.Add(sink);
            return sink;
        }
    }

    private sealed class FakeSink : IOutputSink
    {
        public FakeSink(string deviceId) => DeviceId = deviceId;
        public string DeviceId { get; }
        public bool IsRunning { get; private set; }
        public event EventHandler<Exception>? OutputStoppedWithError;
        public void SimulateError(Exception ex) => OutputStoppedWithError?.Invoke(this, ex);
        public void Start(Func<float[], int, int> pullStereoFloatSamples) => IsRunning = true;
        public void Stop() => IsRunning = false;
        public void Dispose() => Stop();
    }

    private sealed class FakeAnchorClickPlayer : IAnchorClickPlayer
    {
        public bool IsPlaying { get; private set; }
        public string? LastAnchorId { get; private set; }
        public void Start(string anchorDeviceId)
        {
            IsPlaying = true;
            LastAnchorId = anchorDeviceId;
        }
        public void Stop() => IsPlaying = false;
        public void Dispose() => Stop();
    }
}

public sealed class QrAndPacketizerTests
{
    [Fact]
    public void QrCodeGenerator_GeneratesFinderPatternsForJoinUrl()
    {
        QrMatrix matrix = QrCodeGenerator.Encode("http://192.168.1.42:47890/join?t=AbCdEfGhIjKlMnOp");
        Assert.True(matrix.Size >= 29);
        // Top-left 7x7 finder outer corners are dark
        Assert.True(matrix.Modules[0, 0]);
        Assert.True(matrix.Modules[0, 6]);
        Assert.True(matrix.Modules[6, 0]);
        Assert.True(matrix.Modules[3, 3]);
    }

    [Fact]
    public void AudioFramePacketizer_EmitsExact3852BytePackets()
    {
        var packetizer = new AudioFramePacketizer();
        var packets = new List<byte[]>();

        // 20 ms = 960 stereo frames = 1920 floats
        float[] twoFrames = new float[1920 * 2];
        Array.Fill(twoFrames, 0.5f);

        packetizer.PushSamples(twoFrames, 1_000_000L, p => packets.Add(p));

        Assert.Equal(2, packets.Count);
        Assert.All(packets, p => Assert.Equal(AudioConfig.ListenAlongFrameBytes, p.Length));

        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(packets[0].AsSpan(0, 4)));
        Assert.Equal(1_000_000L, BinaryPrimitives.ReadInt64LittleEndian(packets[0].AsSpan(4, 8)));

        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(packets[1].AsSpan(0, 4)));
        Assert.Equal(1_020_000L, BinaryPrimitives.ReadInt64LittleEndian(packets[1].AsSpan(4, 8)));
    }

    [Fact]
    public async Task ListenAlongServer_EndToEnd_ServesJoinAndStreamsBinaryAudioAfterApproval()
    {
        int testPort = 47950 + Random.Shared.Next(10, 40);
        using var server = new ListenAlongServer();
        server.Start("UnitTestPC", testPort);

        Assert.True(server.IsRunning);
        Assert.NotNull(server.JoinUrl);
        Assert.NotNull(server.SessionToken);

        using var http = new HttpClient();
        string joinHtml = await http.GetStringAsync($"http://127.0.0.1:{testPort}/join?t={server.SessionToken}");
        Assert.Contains("EarShare", joinHtml);

        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{testPort}/ws?t={server.SessionToken}&name=TestPhone"), CancellationToken.None);

        // Wait for server to register pending request
        for (int i = 0; i < 20 && server.PendingRequests.Count == 0; i++)
            await Task.Delay(25);

        Assert.Single(server.PendingRequests);
        string listenerId = server.PendingRequests[0].ListenerId;

        // Read "waiting" message
        byte[] recvBuf = new byte[4096];
        WebSocketReceiveResult waitingRes = await ws.ReceiveAsync(recvBuf, CancellationToken.None);
        Assert.Equal(WebSocketMessageType.Text, waitingRes.MessageType);

        // Approve listener
        server.ApproveListener(listenerId);
        WebSocketReceiveResult approvedRes = await ws.ReceiveAsync(recvBuf, CancellationToken.None);
        Assert.Equal(WebSocketMessageType.Text, approvedRes.MessageType);

        // Push 20 ms of stereo audio and confirm binary packet arrives
        float[] samples = new float[AudioConfig.ListenAlongFrameSamplesPerChannel * AudioConfig.Channels];
        Array.Fill(samples, 0.25f);
        server.PushStereoFloatSamples(samples, 500_000L);

        WebSocketReceiveResult audioRes = await ws.ReceiveAsync(recvBuf, CancellationToken.None);
        Assert.Equal(WebSocketMessageType.Binary, audioRes.MessageType);
        Assert.Equal(AudioConfig.ListenAlongFrameBytes, audioRes.Count);

        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        server.Stop();
    }
}
