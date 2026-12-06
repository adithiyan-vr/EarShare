using EarShare.Core.Interfaces;
using EarShare.Core.Models;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace EarShare.Audio;

/// <summary>
/// Enumerates Windows audio render endpoints via WASAPI and watches for hot-plug and default device changes.
/// </summary>
public sealed class WasapiDeviceService : IDeviceService
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly NotificationClient _notificationClient;
    private bool _disposed;

    public WasapiDeviceService()
    {
        _notificationClient = new NotificationClient(this);
        _enumerator.RegisterEndpointNotificationCallback(_notificationClient);
    }

    public event EventHandler? DevicesChanged;
    public event EventHandler<AudioDeviceInfo?>? DefaultDeviceChanged;

    public IReadOnlyList<AudioDeviceInfo> GetActiveRenderDevices()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string? defaultId = GetDefaultDeviceIdSafe();
        MMDeviceCollection collection = _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

        var list = new List<AudioDeviceInfo>(collection.Count);
        foreach (MMDevice device in collection)
        {
            using (device)
            {
                bool isDefault = string.Equals(device.ID, defaultId, StringComparison.Ordinal);
                list.Add(ToDeviceInfo(device, isDefault));
            }
        }
        return list;
    }

    public AudioDeviceInfo? GetDefaultRenderDevice()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        try
        {
            using MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return ToDeviceInfo(device, isDefault: true);
        }
        catch
        {
            return null;
        }
    }

    private string? GetDefaultDeviceIdSafe()
    {
        try
        {
            using MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return device.ID;
        }
        catch
        {
            return null;
        }
    }

    private static AudioDeviceInfo ToDeviceInfo(MMDevice device, bool isDefault)
    {
        string friendlyName = SafeGetName(device);
        AudioDeviceType type = ClassifyDevice(device, friendlyName);
        return new AudioDeviceInfo(device.ID, friendlyName, type, isDefault, device.State == DeviceState.Active);
    }

    private static string SafeGetName(MMDevice device)
    {
        try
        {
            return device.FriendlyName;
        }
        catch
        {
            return device.ID;
        }
    }

    internal static AudioDeviceType ClassifyDevice(MMDevice device, string friendlyName)
    {
        string combined = friendlyName;
        try
        {
            combined = $"{friendlyName} {device.DeviceFriendlyName}";
        }
        catch
        {
            // Ignore property store read errors on virtual/transient devices.
        }

        if (combined.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("AirPods", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Buds", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("BTH", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Bluetooth;
        }

        if (combined.Contains("USB", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Usb;
        }

        if (combined.Contains("Headphone", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Headset", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Earphone", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Jack", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Realtek", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Wired;
        }

        if (combined.Contains("Speaker", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Speaker;
        }

        return AudioDeviceType.Other;
    }

    private void RaiseDevicesChanged() => DevicesChanged?.Invoke(this, EventArgs.Empty);

    private void RaiseDefaultDeviceChanged(string? newDefaultId)
    {
        AudioDeviceInfo? info = null;
        if (!string.IsNullOrEmpty(newDefaultId))
        {
            info = GetDefaultRenderDevice();
        }
        DefaultDeviceChanged?.Invoke(this, info);
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _enumerator.UnregisterEndpointNotificationCallback(_notificationClient);
        }
        catch
        {
            // Ignore errors during teardown.
        }
        _enumerator.Dispose();
    }

    private sealed class NotificationClient : IMMNotificationClient
    {
        private readonly WasapiDeviceService _owner;
        public NotificationClient(WasapiDeviceService owner) => _owner = owner;

        public void OnDeviceStateChanged(string deviceId, DeviceState newState) => _owner.RaiseDevicesChanged();
        public void OnDeviceAdded(string pwstrDeviceId) => _owner.RaiseDevicesChanged();
        public void OnDeviceRemoved(string deviceId) => _owner.RaiseDevicesChanged();

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow == DataFlow.Render && role == Role.Multimedia)
            {
                _owner.RaiseDefaultDeviceChanged(defaultDeviceId);
            }
        }

        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}
