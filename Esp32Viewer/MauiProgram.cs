using CommunityToolkit.Maui;
using Esp32Viewer.Services;
using Esp32Viewer.ViewModels;
using Esp32Viewer.Views;
using Microsoft.Extensions.Logging;
using Syncfusion.Maui.Core.Hosting;

namespace Esp32Viewer;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(
            "Ngo9BigBOggjHTQxAR8/V1JHaF5cWWdCf1FpRmJGdld5fUVHYVZUTXxaS00DNHVRdkdlWXxccXZVQ2FeVEV/XUdWYEo=");

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureSyncfusionCore()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<INetworkScannerService, NetworkScannerService>();
        builder.Services.AddSingleton<IDeviceCacheService, DeviceCacheService>();
        builder.Services.AddSingleton<MainPageViewModel>();
        builder.Services.AddSingleton<ErrorPopupViewModel>();
        builder.Services.AddTransient<MainPage>();

        builder.Services.AddTransientPopup<ScanProgressPopup, MainPageViewModel>();
        builder.Services.AddTransientPopup<ErrorPopup, ErrorPopupViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}