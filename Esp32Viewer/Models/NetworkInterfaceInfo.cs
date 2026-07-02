namespace Esp32Viewer.Models;

public class NetworkInterfaceInfo
{
    public string Name { get; init; } = string.Empty;
    public string IPAddress { get; init; } = string.Empty;
    public string SubnetMask { get; init; } = string.Empty;
    public string DisplayName => $"{Name} ({IPAddress})";
}
