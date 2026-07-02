using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Views;
using Esp32Viewer.ViewModels;
using Esp32Viewer.Views;

namespace Esp32Viewer;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel _viewModel;
    private readonly IPopupService _popupService;
    private readonly ErrorPopupViewModel _errorVm;

    public MainPage(MainPageViewModel viewModel, IPopupService popupService, ErrorPopupViewModel errorVm)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _popupService = popupService;
        _errorVm = errorVm;
        BindingContext = viewModel;

        _viewModel.ScanStarted += OnScanStarted;
        _viewModel.ErrorOccurred += OnErrorOccurred;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.LoadNetworkInterfaces();
        _viewModel.LoadCache();
    }

    private void OnScanStarted(object? sender, EventArgs e)
    {
        _popupService.ShowPopup<MainPageViewModel>(this);
    }

    private void OnErrorOccurred(object? sender, string[] args)
    {
        _errorVm.Title = args.Length > 0 ? args[0] : "Error";
        _errorVm.Message = args.Length > 1 ? args[1] : "An unexpected error occurred.";
        _popupService.ShowPopup<ErrorPopupViewModel>(this);
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainPageViewModel.SelectedDevice) &&
            _viewModel.SelectedDevice is { } device)
        {
            DeviceWebView.Source = new UrlWebViewSource { Url = $"http://{device.IPAddress}/" };
        }
    }

    private void OnWebViewNavigating(object? sender, WebNavigatingEventArgs e)
    {
        // Navigation started — no action needed
    }

    private void OnWebViewNavigationCompleted(object? sender, WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success)
        {
            _errorVm.Title = "Connection Error";
            _errorVm.Message = "Unable to connect to the selected device.";
            _popupService.ShowPopup<ErrorPopupViewModel>(this);
        }
    }
}
