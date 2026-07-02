using Esp32Viewer.Models;

namespace Esp32Viewer.Services;

public interface IDeviceCacheService
{
    void Save(IEnumerable<DeviceInfo> devices);
    List<DeviceInfo> Load();
}
