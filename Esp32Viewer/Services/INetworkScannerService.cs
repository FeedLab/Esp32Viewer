using Esp32Viewer.Models;

namespace Esp32Viewer.Services;

public record ScanProgress(int Current, int Total, int FoundCount);

public interface INetworkScannerService
{
    List<NetworkInterfaceInfo> GetNetworkInterfaces();
    Task<List<DeviceInfo>> ScanAsync(NetworkInterfaceInfo iface, IProgress<ScanProgress> progress, CancellationToken ct, IProgress<DeviceInfo>? deviceFound = null);
}
