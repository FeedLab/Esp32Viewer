using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Esp32Viewer.Models;

namespace Esp32Viewer.Services;

public class NetworkScannerService : INetworkScannerService, IDisposable
{
    private const int DefaultTimeoutMs = 25000;
    private const int DefaultMaxParallelism = 50;
    private const int PingTimeoutMs = 150;

    private readonly HttpClient httpClient = new()
    {
        Timeout = TimeSpan.FromMilliseconds(DefaultTimeoutMs)
    };

    public List<NetworkInterfaceInfo> GetNetworkInterfaces()
    {
        var result = new List<NetworkInterfaceInfo>();
        var activeIp = GetActiveInterfaceIP();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (IsVirtualAdapter(ni)) continue;

            foreach (var unicast in ni.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (unicast.Address.ToString().StartsWith("169.254")) continue;

                result.Add(new NetworkInterfaceInfo
                {
                    Name = ni.Name,
                    IPAddress = unicast.Address.ToString(),
                    SubnetMask = unicast.IPv4Mask?.ToString() ?? "255.255.255.0",
                    IsActive = unicast.Address.ToString() == activeIp
                });
            }
        }
        return result;
    }

#if WINDOWS
    [System.Runtime.InteropServices.DllImport("iphlpapi.dll")]
    private static extern int GetBestInterface(uint destAddr, out uint bestIfIndex);
#endif

    private static readonly string[] VirtualAdapterKeywords =
    {
        "virtual", "vmware", "virtualbox", "hyper-v", "vethernet", "wsl",
        "loopback", "tap", "tailscale", "zerotier", "docker", "bluetooth", "vpn"
    };

    private static bool IsVirtualAdapter(NetworkInterface ni)
    {
        if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            return true;
        var text = (ni.Name + " " + ni.Description).ToLowerInvariant();
        return VirtualAdapterKeywords.Any(text.Contains);
    }

    public string? GetActiveInterfaceIP()
    {
#if WINDOWS
        try
        {
            // 8.8.8.8 in network byte order; nothing is sent — we only read the routing decision.
            var dest = BitConverter.ToUInt32(new byte[] { 8, 8, 8, 8 }, 0);
            if (GetBestInterface(dest, out var ifIndex) == 0)
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || IsVirtualAdapter(ni)) continue;
                    var props = ni.GetIPProperties();
                    int index;
                    try { index = props.GetIPv4Properties()?.Index ?? -1; } catch { continue; }
                    if (index != (int)ifIndex) continue;

                    var ip = props.UnicastAddresses.FirstOrDefault(u =>
                        u.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !u.Address.ToString().StartsWith("169.254"));
                    if (ip is not null) return ip.Address.ToString();
                }
            }
        }
        catch { /* fall through to UDP probe */ }
#endif
        // Cross-platform fallback: UDP connect trick (no packet sent).
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect("8.8.8.8", 65530);
            return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
        }
        catch
        {
            return null; // e.g. no network / offline — caller falls back
        }
    }

    public async Task<List<DeviceInfo>> ScanAsync(IReadOnlyList<NetworkInterfaceInfo> ifaces, IProgress<ScanProgress> progress, CancellationToken ct, IProgress<DeviceInfo>? deviceFound = null)
    {
        var hostAddresses = ifaces
            .Where(i => !string.IsNullOrEmpty(i.IPAddress))       // skip the "All" sentinel itself
            .SelectMany(i => GetHostAddresses(i.IPAddress, i.SubnetMask))
            .Distinct()
            .ToList();

        // Phase 1: ping all hosts in parallel, keep only live ones
        // Android does not allow ICMP for non-root apps — skip and scan all hosts directly
#if ANDROID
        var liveHosts = hostAddresses;
#else
        var pingTasks = hostAddresses.Select(async ip =>
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(ip, PingTimeoutMs);
                return reply.Status == IPStatus.Success ? ip : null;
            }
            catch { return null; }
        });
        var liveHosts = (await Task.WhenAll(pingTasks))
            .Where(ip => ip is not null)
            .Select(ip => ip!)
            .ToList();
#endif

        // Phase 2: HTTP check only on live hosts
        var total = liveHosts.Count;
        var results = new System.Collections.Concurrent.ConcurrentBag<DeviceInfo>();
        var processed = 0;

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = DefaultMaxParallelism,
            CancellationToken = ct
        };

        try
        {
            await Parallel.ForEachAsync(liveHosts, options, async (ip, innerCt) =>
            {
                try
                {
                    var response = await httpClient.GetAsync($"http://{ip}/", innerCt);
                    if (response.IsSuccessStatusCode)
                    {
                        var content = await response.Content.ReadAsStringAsync(innerCt);
                        if (IsEspHomeDevice(content))
                        {
                            var name = await GetDeviceNameAsync(ip, innerCt);
                            var device = new DeviceInfo { IPAddress = ip, Name = name };
                            deviceFound?.Report(device);
                            results.Add(device);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // Ignore connection failures, timeouts, invalid responses
                }
                finally
                {
                    var current = Interlocked.Increment(ref processed);
                    progress.Report(new ScanProgress(current, total, results.Count));
                }
            });
        }
        catch (OperationCanceledException)
        {
            // Return whatever was discovered before cancellation
        }

        return results
            .GroupBy(d => d.IPAddress)
            .Select(g => g.First())
            .OrderBy(d => d.IPAddress, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> GetHostAddresses(string localIp, string subnetMask)
    {
        var ipBytes = IPAddress.Parse(localIp).GetAddressBytes();
        var maskBytes = IPAddress.Parse(subnetMask).GetAddressBytes();

        var networkBytes = new byte[4];
        var broadcastBytes = new byte[4];
        for (int i = 0; i < 4; i++)
        {
            networkBytes[i] = (byte)(ipBytes[i] & maskBytes[i]);
            broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
        }

        var network = BitConverter.ToUInt32(networkBytes.Reverse().ToArray(), 0);
        var broadcast = BitConverter.ToUInt32(broadcastBytes.Reverse().ToArray(), 0);

        var hosts = new List<string>();
        for (uint addr = network + 1; addr < broadcast; addr++)
        {
            var bytes = BitConverter.GetBytes(addr).Reverse().ToArray();
            hosts.Add(new IPAddress(bytes).ToString());
        }

        return hosts;
    }

    private async Task<string?> GetDeviceNameAsync(string ip, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(2000);
            using var response = await httpClient.GetAsync(
                $"http://{ip}/events",
                HttpCompletionOption.ResponseHeadersRead,
                cts.Token);
            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var reader = new StreamReader(stream);
            string? lastEvent = null;
            while (!cts.Token.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cts.Token);
                if (line is null) break;
                if (line.StartsWith("event:"))
                    lastEvent = line[6..].Trim();
                else if (line.StartsWith("data:") && lastEvent == "ping")
                    return JsonDocument.Parse(line[5..].Trim())
                        .RootElement.GetProperty("title").GetString();
            }
        }
        catch { }
        return null;
    }

    private static bool IsEspHomeDevice(string content) =>
        content.Contains("<esp-app>", StringComparison.Ordinal) ||
        content.Contains("oi.esphome.io", StringComparison.Ordinal);

    public void Dispose() => httpClient.Dispose();
}
