namespace EarShare.Core.Models;

public enum AudioDeviceType
{
    Bluetooth,
    Wired,
    Usb,
    Speaker,
    Other
}

public sealed record AudioDeviceInfo(
    string Id,
    string FriendlyName,
    AudioDeviceType DeviceType,
    bool IsDefault,
    bool IsActive)
{
    public string TypeBadge => DeviceType switch
    {
        AudioDeviceType.Bluetooth => "BT",
        AudioDeviceType.Wired => "Wired",
        AudioDeviceType.Usb => "USB",
        AudioDeviceType.Speaker => "Speaker",
        _ => "Audio"
    };
}

public enum SessionState
{
    Idle,
    Starting,
    Sharing,
    Degraded,
    Restarting
}

public sealed record OutputPipelineConfig(
    string DeviceId,
    string Label,
    AudioDeviceType DeviceType,
    float Volume = AudioConfig.DefaultStartVolume,
    bool IsMuted = false,
    int DelayMs = 0);

public sealed record OutputPipelineStatus(
    string DeviceId,
    string Label,
    AudioDeviceType DeviceType,
    float Volume,
    bool IsMuted,
    int DelayMs,
    double BufferFillMs,
    double TargetFillMs,
    long UnderrunCount,
    long OverflowCount,
    double ResampleRatio,
    bool IsConnected,
    bool IsStuttering);

public sealed record SessionSnapshot(
    SessionState State,
    AudioDeviceInfo? AnchorDevice,
    IReadOnlyList<OutputPipelineStatus> Outputs,
    string StatusText,
    string? WarningMessage,
    string? WarningActionLabel,
    bool IsTestClickActive,
    bool IsSilentCapture);

public sealed class DeviceProfile
{
    public string Label { get; set; } = string.Empty;
    public float Volume { get; set; } = AudioConfig.DefaultStartVolume;
    public int DelayMs { get; set; }
    public string? DelayMeasuredAgainst { get; set; }
}

public sealed class ProfilesDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string? ThemeId { get; set; }
    public Dictionary<string, DeviceProfile> Devices { get; set; } = new(StringComparer.Ordinal);
}

public sealed record ListenerRequest(
    string ListenerId,
    string DeviceName,
    DateTimeOffset RequestedAt);

public sealed record ConnectedListener(
    string ListenerId,
    string DeviceName,
    DateTimeOffset ConnectedAt);
