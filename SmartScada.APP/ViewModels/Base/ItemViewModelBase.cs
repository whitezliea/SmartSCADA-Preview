using CommunityToolkit.Mvvm.ComponentModel;

namespace SmartScada.App.ViewModels.Base;

public abstract partial class ItemViewModelBase : ViewModelBase
{
    [ObservableProperty]
    private string id = string.Empty;

    [ObservableProperty]
    private string displayName = string.Empty;

    [ObservableProperty]
    private string? description;
}
