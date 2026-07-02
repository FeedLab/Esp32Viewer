namespace Esp32Viewer.Models;

public class DeviceInfo
{
    public string IPAddress { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string DisplayName => Name is { Length: > 0 } ? $"{Name} ({IPAddress})" : IPAddress;
}
