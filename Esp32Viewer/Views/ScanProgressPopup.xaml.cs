using CommunityToolkit.Maui.Views;
using Esp32Viewer.ViewModels;

namespace Esp32Viewer.Views;

public partial class ScanProgressPopup : Popup
{
    private readonly MainPageViewModel _viewModel;

    public ScanProgressPopup(MainPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _viewModel = viewModel;
        _viewModel.ScanFinished += OnScanFinished;
    }

    private async void OnScanFinished(object? sender, EventArgs e)
    {
        _viewModel.ScanFinished -= OnScanFinished;
        await CloseAsync();
    }
}
