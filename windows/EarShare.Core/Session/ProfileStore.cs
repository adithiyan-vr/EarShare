using System.Text.Json;
using EarShare.Core.Interfaces;
using EarShare.Core.Models;

namespace EarShare.Core.Session;

/// <summary>
/// Persists per-device volume and delay offsets locally in %APPDATA%/EarShare/profiles.json.
/// </summary>
public sealed class ProfileStore : IProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public ProfileStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EarShare",
            "profiles.json");
    }

    public ProfilesDocument Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_filePath))
                    return new ProfilesDocument();

                string json = File.ReadAllText(_filePath);
                var doc = JsonSerializer.Deserialize<ProfilesDocument>(json, JsonOptions);
                return doc ?? new ProfilesDocument();
            }
            catch (Exception) when (File.Exists(_filePath))
            {
                // Corrupt profile file should not crash the app; start fresh safely.
                return new ProfilesDocument();
            }
        }
    }

    public void Save(ProfilesDocument document)
    {
        lock (_gate)
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tempPath = _filePath + ".tmp";
            string json = JsonSerializer.Serialize(document, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }
    }

    public DeviceProfile? GetProfile(string deviceId)
    {
        ProfilesDocument doc = Load();
        return doc.Devices.TryGetValue(deviceId, out DeviceProfile? profile) ? profile : null;
    }

    public void SaveDeviceProfile(string deviceId, DeviceProfile profile)
    {
        lock (_gate)
        {
            ProfilesDocument doc = Load();
            doc.Devices[deviceId] = new DeviceProfile
            {
                Label = profile.Label,
                Volume = AudioConfig.ClampGain(profile.Volume),
                DelayMs = AudioConfig.ClampDelayMs(profile.DelayMs),
                DelayMeasuredAgainst = profile.DelayMeasuredAgainst
            };
            Save(doc);
        }
    }
}
