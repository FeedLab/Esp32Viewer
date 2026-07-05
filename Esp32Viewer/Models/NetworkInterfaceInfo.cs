namespace Esp32Viewer.Models;

public class NetworkInterfaceInfo
{
    public string Name { get; init; } = string.Empty;
    public string IPAddress { get; init; } = string.Empty;
    public string SubnetMask { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public bool IsAll { get; init; }
    public string DisplayName => IsAll
        ? "All networks"
        : IsActive ? $"🟢 {Name} ({IPAddress})" : $"{Name} ({IPAddress})";

    public static NetworkInterfaceInfo All { get; } = new() { IsAll = true, Name = "All networks" };
}
