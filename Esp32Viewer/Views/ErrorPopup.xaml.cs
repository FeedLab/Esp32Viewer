using CommunityToolkit.Maui.Views;
using Esp32Viewer.ViewModels;

namespace Esp32Viewer.Views;

public partial class ErrorPopup : Popup
{
    public ErrorPopup(ErrorPopupViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    private async void OnOkClicked(object? sender, EventArgs e) => await CloseAsync();
}
