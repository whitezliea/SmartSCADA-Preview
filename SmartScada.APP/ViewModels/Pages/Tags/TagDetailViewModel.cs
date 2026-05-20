using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Tags;

public partial class TagDetailViewModel : ViewModelBase
{
    [ObservableProperty]
    private string tagName = string.Empty;

    [ObservableProperty]
    private object? currentValue;

    [ObservableProperty]
    private string dataType = string.Empty;

    [ObservableProperty]
    private string quality = string.Empty;

    [ObservableProperty]
    private DateTime lastUpdateTime;
}
