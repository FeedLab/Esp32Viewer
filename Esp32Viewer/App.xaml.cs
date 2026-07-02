using Microsoft.Extensions.DependencyInjection;

namespace Esp32Viewer;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());

        if (Microsoft.Maui.Devices.DeviceInfo.Platform == DevicePlatform.WinUI ||
            Microsoft.Maui.Devices.DeviceInfo.Platform == DevicePlatform.MacCatalyst)
        {
            var scale = 0.65;
            window.Width = 1920 * scale;
            window.Height = 1080 * scale;
        }
              
        return window;
    }
}