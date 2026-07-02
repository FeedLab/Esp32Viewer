using CommunityToolkit.Mvvm.ComponentModel;

namespace Esp32Viewer.ViewModels;

public partial class ErrorPopupViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;
}
