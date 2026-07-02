using System.Text.Json;
using Esp32Viewer.Models;

namespace Esp32Viewer.Services;

public class DeviceCacheService : IDeviceCacheService
{
    private const string CacheKey = "cached_devices";

    private record CachedEntry(string IPAddress, string? Name);

    public void Save(IEnumerable<DeviceInfo> devices)
    {
        var json = JsonSerializer.Serialize(
            devices.Select(d => new CachedEntry(d.IPAddress, d.Name)).ToList());
        Preferences.Default.Set(CacheKey, json);
    }

    public List<DeviceInfo> Load()
    {
        var json = Preferences.Default.Get(CacheKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            return [];

        try
        {
            var entries = JsonSerializer.Deserialize<List<CachedEntry>>(json);
            return entries?.Select(e => new DeviceInfo { IPAddress = e.IPAddress, Name = e.Name })
                           .ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }
}
