using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Esp32Viewer.Models;
using Esp32Viewer.Services;
using Microsoft.Extensions.Logging;

namespace Esp32Viewer.ViewModels;

public partial class MainPageViewModel : ObservableObject
{
    private readonly INetworkScannerService _scanner;
    private readonly IDeviceCacheService _cache;
    private readonly ILogger<MainPageViewModel> _logger;

    private CancellationTokenSource? _cts;
    private Task? _backgroundScanTask;
    private readonly IProgress<DeviceInfo> _deviceFoundProgress;
    private HashSet<string> _savedIPs = [];

    [ObservableProperty]
    private ObservableCollection<NetworkInterfaceInfo> _networkInterfaces = [];

    [ObservableProperty]
    private NetworkInterfaceInfo? _selectedInterface;

    public bool HasMultipleInterfaces => NetworkInterfaces.Count > 1;

    partial void OnNetworkInterfacesChanged(ObservableCollection<NetworkInterfaceInfo> value) =>
        OnPropertyChanged(nameof(HasMultipleInterfaces));

    [ObservableProperty]
    private ObservableCollection<DeviceInfo> _devices = [];

    public bool HasDevices => Devices.Count > 0;
    public bool HasSavedDevices { get; private set; }

    partial void OnDevicesChanged(ObservableCollection<DeviceInfo> value)
    {
        value.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasDevices));
            SaveDevicesCommand.NotifyCanExecuteChanged();
        };
        OnPropertyChanged(nameof(HasDevices));
        SaveDevicesCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    private DeviceInfo? _selectedDevice;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private int _processedHosts;

    [ObservableProperty]
    private int _totalHosts;

    [ObservableProperty]
    private int _foundCount;

    public double ProgressPercent =>
        TotalHosts > 0 ? (double)ProcessedHosts / TotalHosts * 100 : 0;

    public string StatusText =>
        TotalHosts > 0
            ? $"Scanning {ProcessedHosts} of {TotalHosts} hosts"
            : "Preparing scan...";

    partial void OnProcessedHostsChanged(int value) => OnPropertyChanged(nameof(ProgressPercent));
    partial void OnTotalHostsChanged(int value)
    {
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(StatusText));
    }

    public event EventHandler? ScanStarted;
    public event EventHandler? ScanFinished;
    public event EventHandler<string[]>? ErrorOccurred;

    public MainPageViewModel(
        INetworkScannerService scanner,
        IDeviceCacheService cache,
        ILogger<MainPageViewModel> logger)
    {
        _scanner = scanner;
        _cache = cache;
        _logger = logger;
        _deviceFoundProgress = new Progress<DeviceInfo>(device =>
        {
            if (!Devices.Any(d => d.IPAddress == device.IPAddress))
            {
                Devices.Add(device);
                SelectedDevice ??= device;
            }
        });
        _savedIPs = [.. _cache.Load().Select(d => d.IPAddress)];
        HasSavedDevices = _savedIPs.Count > 0;
    }

    public void LoadNetworkInterfaces()
    {
        var ifaces = _scanner.GetNetworkInterfaces();
        var list = new ObservableCollection<NetworkInterfaceInfo>();
        if (ifaces.Count > 1) list.Add(NetworkInterfaceInfo.All);   // "All" first → default
        foreach (var i in ifaces) list.Add(i);
        NetworkInterfaces = list;

        var saved = Preferences.Default.Get("SelectedInterfaceKey", string.Empty);
        SelectedInterface =
            (saved == "__ALL__" ? NetworkInterfaces.FirstOrDefault(i => i.IsAll) : null)
            ?? NetworkInterfaces.FirstOrDefault(i => !i.IsAll && i.IPAddress == saved)
            ?? NetworkInterfaces.FirstOrDefault();   // "All" when multiple, else the single NIC
    }

    partial void OnSelectedInterfaceChanged(NetworkInterfaceInfo? value)
    {
        if (value is not null)
            Preferences.Default.Set("SelectedInterfaceKey", value.IsAll ? "__ALL__" : value.IPAddress);
    }

    private List<NetworkInterfaceInfo> ResolveScanTargets() =>
        SelectedInterface is null ? []
        : SelectedInterface.IsAll ? NetworkInterfaces.Where(i => !i.IsAll).ToList()
        : [SelectedInterface];

    public void LoadCache()
    {
        var cached = _cache.Load();
        Devices = new ObservableCollection<DeviceInfo>(cached);
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanAsync()
    {
        // Cancel any running background scan first
        if (_backgroundScanTask is not null)
        {
            _cts?.Cancel();
            try { await _backgroundScanTask; } catch { }
            _backgroundScanTask = null;
            _cts?.Dispose();
            _cts = null;
        }

        IsScanning = true;
        ScanCommand.NotifyCanExecuteChanged();

        _cts = new CancellationTokenSource();
        ProcessedHosts = 0;
        TotalHosts = 0;
        FoundCount = 0;
        Devices.Clear();

        ScanStarted?.Invoke(this, EventArgs.Empty);

        string[]? errorArgs = null;
        bool wasCancelled = false;
        int foundCount = 0;

        var targets = ResolveScanTargets();
        if (targets.Count == 0)
        {
            errorArgs = ["Network Error", "No network interface selected."];
        }
        else try
        {
            var progress = new Progress<ScanProgress>(p =>
            {
                ProcessedHosts = p.Current;
                TotalHosts = p.Total;
                FoundCount = p.FoundCount;
            });

            var results = await _scanner.ScanAsync(targets, progress, _cts.Token, _deviceFoundProgress);
            foundCount = results.Count;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("IP address"))
        {
            _logger.LogError(ex, "Failed to determine local IP address");
            errorArgs = ["Network Error", "Unable to determine local IP address."];
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Network scan failed");
            errorArgs = ["Scan Error", "An error occurred during the network scan."];
        }
        finally
        {
            wasCancelled = _cts?.IsCancellationRequested ?? false;
            IsScanning = false;
            ScanCommand.NotifyCanExecuteChanged();
            ScanFinished?.Invoke(this, EventArgs.Empty); // closes progress popup first
        }

        // Handle results after progress popup has been signalled to close
        if (errorArgs != null)
        {
            ErrorOccurred?.Invoke(this, errorArgs);
        }
        else if (!wasCancelled)
        {
            if (foundCount > 0)
            {
                SelectedDevice ??= Devices.FirstOrDefault();
            }
            else
            {
                ErrorOccurred?.Invoke(this, ["No Devices Found", "No compatible devices were found on the network."]);
            }
        }

        // Start background loop if scan completed without cancellation and we have interfaces
        if (!wasCancelled && targets.Count > 0 && errorArgs is null)
        {
            _backgroundScanTask = RunBackgroundScanLoopAsync(targets, _cts!.Token);
        }
        else
        {
            _cts?.Dispose();
            _cts = null;
        }
    }

    private async Task RunBackgroundScanLoopAsync(IReadOnlyList<NetworkInterfaceInfo> ifaces, CancellationToken ct)
    {
        var noOpProgress = new Progress<ScanProgress>(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _scanner.ScanAsync(ifaces, noOpProgress, ct, _deviceFoundProgress);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Background scan iteration failed");
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveDevices))]
    private void SaveDevices()
    {
        _cache.Save(Devices);
        _savedIPs = [.. Devices.Select(d => d.IPAddress)];
        HasSavedDevices = true;
        OnPropertyChanged(nameof(HasSavedDevices));
        SaveDevicesCommand.NotifyCanExecuteChanged();
    }

    private bool CanSaveDevices()
    {
        var current = Devices.Select(d => d.IPAddress).ToHashSet();
        return current.Count > 0 && !current.SetEquals(_savedIPs);
    }

    [RelayCommand]
    private void ForgetDevices()
    {
        _cache.Save([]);
        _savedIPs = [];
        HasSavedDevices = false;
        OnPropertyChanged(nameof(HasSavedDevices));
        Devices.Clear();
        SelectedDevice = null;
        SaveDevicesCommand.NotifyCanExecuteChanged();
    }

    private bool CanScan() => !IsScanning;

    [RelayCommand]
    private void CancelScan()
    {
        _cts?.Cancel();
    }
}
