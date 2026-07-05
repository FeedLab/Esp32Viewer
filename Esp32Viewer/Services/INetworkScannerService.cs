using Esp32Viewer.Models;

namespace Esp32Viewer.Services;

public record ScanProgress(int Current, int Total, int FoundCount);

public interface INetworkScannerService
{
    List<NetworkInterfaceInfo> GetNetworkInterfaces();
    string? GetActiveInterfaceIP();
    Task<List<DeviceInfo>> ScanAsync(IReadOnlyList<NetworkInterfaceInfo> ifaces, IProgress<ScanProgress> progress, CancellationToken ct, IProgress<DeviceInfo>? deviceFound = null);
}
