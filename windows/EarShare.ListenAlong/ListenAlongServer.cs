using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using EarShare.Core;
using EarShare.Core.Interfaces;
using EarShare.Core.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace EarShare.ListenAlong;

/// <summary>
/// Local-network Kestrel HTTP + WebSocket host for Listen Along.
/// Off by default; protects sessions with an ephemeral random token and requires
/// explicit host approval for up to 3 phone listeners.
/// </summary>
public sealed class ListenAlongServer : IListenAlongHost
{
    private readonly string _webAssetsDir;
    private readonly AudioFramePacketizer _packetizer = new();
    private readonly ConcurrentDictionary<string, ListenerClient> _clients = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    private WebApplication? _app;
    private string? _sessionToken;
    private string? _joinUrl;
    private string _hostDisplayName = Environment.MachineName;
    private int _port = AudioConfig.ListenAlongDefaultPort;
    private bool _disposed;

    public ListenAlongServer(string? webAssetsDir = null)
    {
        _webAssetsDir = webAssetsDir ?? ResolveWebAssetsDir();
    }

    public bool IsRunning { get { lock (_gate) return _app is not null; } }
    public string? JoinUrl { get { lock (_gate) return _joinUrl; } }
    public string? SessionToken { get { lock (_gate) return _sessionToken; } }

    public IReadOnlyList<ListenerRequest> PendingRequests =>
        _clients.Values
            .Where(c => c.State == ListenerState.Pending)
            .OrderBy(c => c.RequestedAt)
            .Select(c => new ListenerRequest(c.Id, c.DisplayName, c.RequestedAt))
            .ToList();

    public IReadOnlyList<ConnectedListener> ConnectedListeners =>
        _clients.Values
            .Where(c => c.State == ListenerState.Approved)
            .OrderBy(c => c.RequestedAt)
            .Select(c => new ConnectedListener(c.Id, c.DisplayName, c.ApprovedAt ?? c.RequestedAt))
            .ToList();

    public event EventHandler? StateChanged;

    public void Start(string hostDisplayName, int port = AudioConfig.ListenAlongDefaultPort)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_app is not null) return;

            _hostDisplayName = string.IsNullOrWhiteSpace(hostDisplayName) ? Environment.MachineName : hostDisplayName.Trim();
            _sessionToken = GenerateToken();
            _packetizer.Reset();
            _clients.Clear();

            WebApplication? startedApp = null;
            int boundPort = port;
            Exception? lastBindError = null;

            for (int candidatePort = port; candidatePort < port + 10; candidatePort++)
            {
                try
                {
                    WebApplicationBuilder builder = WebApplication.CreateBuilder();
                    builder.Logging.ClearProviders(); // RULES.md: no tokens, audio, or personal names in logs.
                    builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Any, candidatePort));

                    WebApplication candidateApp = builder.Build();
                    candidateApp.UseWebSockets();
                    ConfigureRoutes(candidateApp);
                    candidateApp.StartAsync().GetAwaiter().GetResult();

                    startedApp = candidateApp;
                    boundPort = candidatePort;
                    break;
                }
                catch (Exception ex)
                {
                    lastBindError = ex;
                }
            }

            if (startedApp is null)
            {
                _sessionToken = null;
                throw new InvalidOperationException($"Could not bind local Listen Along port {port}: {lastBindError?.Message}", lastBindError);
            }

            string ip = GetLocalLanIpv4() ?? "127.0.0.1";
            _port = boundPort;
            _app = startedApp;
            _joinUrl = $"http://{ip}:{boundPort}/join?t={_sessionToken}";
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        WebApplication? appToStop;
        lock (_gate)
        {
            appToStop = _app;
            _app = null;
            _sessionToken = null;
            _joinUrl = null;
        }

        foreach (ListenerClient client in _clients.Values)
        {
            client.Complete();
        }
        _clients.Clear();

        if (appToStop is not null)
        {
            try { appToStop.StopAsync().GetAwaiter().GetResult(); } catch { }
            try { appToStop.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApproveListener(string listenerId)
    {
        if (!_clients.TryGetValue(listenerId, out ListenerClient? client)) return;

        int approvedCount = _clients.Values.Count(c => c.State == ListenerState.Approved);
        if (approvedCount >= AudioConfig.ListenAlongMaxListeners)
        {
            DenyListener(listenerId);
            return;
        }

        client.State = ListenerState.Approved;
        client.ApprovedAt = DateTimeOffset.UtcNow;
        client.EnqueueControlJson(JsonSerializer.Serialize(new
        {
            type = "status",
            state = "approved",
            hostName = _hostDisplayName,
            sampleRateHz = AudioConfig.SampleRateHz,
            channels = AudioConfig.Channels,
            frameMs = AudioConfig.ListenAlongFrameMs,
            jitterMinMs = AudioConfig.ListenAlongJitterMinMs,
            jitterMaxMs = AudioConfig.ListenAlongJitterMaxMs
        }));

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DenyListener(string listenerId)
    {
        if (_clients.TryRemove(listenerId, out ListenerClient? client))
        {
            client.State = ListenerState.Closed;
            client.EnqueueControlJson(JsonSerializer.Serialize(new { type = "status", state = "denied" }));
            client.Complete();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void RemoveListener(string listenerId)
    {
        if (_clients.TryRemove(listenerId, out ListenerClient? client))
        {
            client.State = ListenerState.Closed;
            client.EnqueueControlJson(JsonSerializer.Serialize(new { type = "status", state = "removed" }));
            client.Complete();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void PushStereoFloatSamples(ReadOnlySpan<float> interleavedStereoSamples, long captureTimeUs)
    {
        if (!IsRunning) return;
        if (_clients.IsEmpty) return;

        bool anyApproved = false;
        foreach (ListenerClient c in _clients.Values)
        {
            if (c.State == ListenerState.Approved)
            {
                anyApproved = true;
                break;
            }
        }
        if (!anyApproved) return;

        _packetizer.PushSamples(interleavedStereoSamples, captureTimeUs, packet =>
        {
            foreach (ListenerClient client in _clients.Values)
            {
                if (client.State == ListenerState.Approved)
                {
                    client.EnqueueAudio(packet);
                }
            }
        });
    }

    private void ConfigureRoutes(WebApplication app)
    {
        app.MapGet("/join", async context =>
        {
            string? token = context.Request.Query["t"];
            if (!IsTokenValid(token))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(
                    "<!doctype html><html><body style='background:#0F1117;color:#F2F4F8;font-family:sans-serif;padding:24px'>" +
                    "<h2>Link expired or invalid</h2><p>Ask the host to share the current Listen Along QR code.</p></body></html>");
                return;
            }

            await ServeAssetAsync(context, "index.html", "text/html; charset=utf-8");
        });

        app.MapGet("/listener.js", async context =>
            await ServeAssetAsync(context, "listener.js", "application/javascript; charset=utf-8"));

        app.MapGet("/favicon.svg", async context =>
            await ServeAssetAsync(context, "favicon.svg", "image/svg+xml"));

        app.MapGet("/api/info", (HttpRequest request) =>
        {
            string? token = request.Query["t"];
            if (!IsTokenValid(token))
                return Results.Unauthorized();

            return Results.Json(new
            {
                hostName = _hostDisplayName,
                sampleRateHz = AudioConfig.SampleRateHz,
                channels = AudioConfig.Channels,
                frameMs = AudioConfig.ListenAlongFrameMs,
                jitterMinMs = AudioConfig.ListenAlongJitterMinMs,
                jitterMaxMs = AudioConfig.ListenAlongJitterMaxMs,
                maxListeners = AudioConfig.ListenAlongMaxListeners
            });
        });

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            string? token = context.Request.Query["t"];
            if (!IsTokenValid(token))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            string rawName = context.Request.Query["name"].ToString();
            string deviceName = SanitizeDeviceName(rawName);

            using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();

            int activeCount = _clients.Values.Count(c => c.State is ListenerState.Approved or ListenerState.Pending);
            if (activeCount >= AudioConfig.ListenAlongMaxListeners)
            {
                byte[] fullMsg = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
                {
                    type = "status",
                    state = "full",
                    reason = "Session is full (3 of 3 listeners)."
                }));
                await socket.SendAsync(fullMsg, WebSocketMessageType.Text, true, CancellationToken.None);
                await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Session full", CancellationToken.None);
                return;
            }

            string id = Guid.NewGuid().ToString("N")[..8];
            var client = new ListenerClient(id, deviceName);
            _clients[id] = client;
            StateChanged?.Invoke(this, EventArgs.Empty);

            client.EnqueueControlJson(JsonSerializer.Serialize(new
            {
                type = "status",
                state = "waiting",
                hostName = _hostDisplayName
            }));

            try
            {
                await PumpClientAsync(client, socket, context.RequestAborted);
            }
            finally
            {
                _clients.TryRemove(id, out _);
                client.Complete();
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    private static async Task PumpClientAsync(ListenerClient client, WebSocket socket, CancellationToken ct)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task receiveLoop = Task.Run(async () =>
        {
            byte[] buf = new byte[256];
            try
            {
                while (socket.State == WebSocketState.Open && !linkedCts.IsCancellationRequested)
                {
                    WebSocketReceiveResult result = await socket.ReceiveAsync(buf, linkedCts.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        break;
                    }
                }
            }
            catch
            {
                // Client disconnected.
            }
            finally
            {
                linkedCts.Cancel();
            }
        }, CancellationToken.None);

        try
        {
            await foreach (OutboundMessage msg in client.Reader.ReadAllAsync(linkedCts.Token))
            {
                if (socket.State != WebSocketState.Open) break;
                WebSocketMessageType msgType = msg.IsBinary ? WebSocketMessageType.Binary : WebSocketMessageType.Text;
                await socket.SendAsync(msg.Payload, msgType, endOfMessage: true, linkedCts.Token);
            }
        }
        catch
        {
            // Disconnected or cancelled.
        }
        finally
        {
            linkedCts.Cancel();
            try { await receiveLoop; } catch { }
            if (socket.State == WebSocketState.CloseReceived)
            {
                try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None); }
                catch { }
            }
            else if (socket.State == WebSocketState.Open)
            {
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Session ended", CancellationToken.None); }
                catch { }
            }
        }
    }

    private async Task ServeAssetAsync(HttpContext context, string fileName, string contentType)
    {
        string path = Path.Combine(_webAssetsDir, fileName);
        if (File.Exists(path))
        {
            context.Response.ContentType = contentType;
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.SendFileAsync(path);
            return;
        }

        // Fallback to embedded web-listener assets so a single-file EarShare.exe works standalone.
        await using Stream? embedded = typeof(ListenAlongServer).Assembly
            .GetManifestResourceStream($"EarShare.ListenAlong.web.{fileName}");
        if (embedded is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = contentType;
        context.Response.Headers.CacheControl = "no-store";
        await embedded.CopyToAsync(context.Response.Body, context.RequestAborted);
    }

    private bool IsTokenValid(string? token)
    {
        lock (_gate)
        {
            return _sessionToken is not null
                   && !string.IsNullOrEmpty(token)
                   && CryptographicOperations.FixedTimeEquals(
                       Encoding.UTF8.GetBytes(_sessionToken),
                       Encoding.UTF8.GetBytes(token));
        }
    }

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[12];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string SanitizeDeviceName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return "Phone listener";
        string trimmed = rawName.Trim();
        return trimmed.Length > 32 ? trimmed[..32] : trimmed;
    }

    private static string? GetLocalLanIpv4()
    {
        try
        {
            var candidates = new List<(int Score, string Ip)>();

            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                string desc = $"{ni.Name} {ni.Description}";
                bool isVirtual =
                    desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("vEthernet", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("WSL", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VMware", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Docker", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Tailscale", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Hamachi", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("TAP-", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VPN", StringComparison.OrdinalIgnoreCase);

                IPInterfaceProperties props = ni.GetIPProperties();
                bool hasGateway = props.GatewayAddresses.Count > 0;

                foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                {
                    if (addr.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr.Address))
                        continue;

                    string ip = addr.Address.ToString();
                    if (ip.StartsWith("169.254.", StringComparison.Ordinal)) continue; // APIPA link-local

                    int score = 0;
                    if (!isVirtual) score += 100;
                    if (hasGateway) score += 50;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 25;
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet) score += 15;
                    if (ip.StartsWith("192.168.", StringComparison.Ordinal) || ip.StartsWith("10.", StringComparison.Ordinal)) score += 10;

                    candidates.Add((score, ip));
                }
            }

            if (candidates.Count > 0)
            {
                return candidates.OrderByDescending(c => c.Score).First().Ip;
            }
        }
        catch
        {
            // Fallback below.
        }
        return null;
    }

    private static string ResolveWebAssetsDir()
    {
        string baseDir = AppContext.BaseDirectory;
        string candidate = Path.Combine(baseDir, "web-listener");
        if (Directory.Exists(candidate)) return candidate;

        // Dev fallback when running from bin/Debug/net10.0-windows
        DirectoryInfo? dir = new(baseDir);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string probe = Path.Combine(dir.FullName, "web-listener");
            if (Directory.Exists(probe)) return probe;
            dir = dir.Parent;
        }
        return candidate;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    private enum ListenerState
    {
        Pending,
        Approved,
        Closed
    }

    private readonly record struct OutboundMessage(bool IsBinary, byte[] Payload);

    private sealed class ListenerClient
    {
        private readonly Channel<OutboundMessage> _channel = Channel.CreateBounded<OutboundMessage>(
            new BoundedChannelOptions(24)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });

        public string Id { get; }
        public string DisplayName { get; }
        public DateTimeOffset RequestedAt { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? ApprovedAt { get; set; }
        public volatile ListenerState State = ListenerState.Pending;

        public ListenerClient(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public ChannelReader<OutboundMessage> Reader => _channel.Reader;

        public void EnqueueControlJson(string json)
        {
            _channel.Writer.TryWrite(new OutboundMessage(false, Encoding.UTF8.GetBytes(json)));
        }

        public void EnqueueAudio(byte[] packet)
        {
            _channel.Writer.TryWrite(new OutboundMessage(true, packet));
        }

        public void Complete()
        {
            _channel.Writer.TryComplete();
        }
    }
}
