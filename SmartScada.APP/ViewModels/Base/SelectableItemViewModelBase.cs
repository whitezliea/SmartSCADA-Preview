using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.Application.Interfaces.Logs;

namespace SmartScada.App.ViewModels.Base;

public abstract partial class SelectableItemViewModelBase : ItemViewModelBase
{
    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private bool isEnabled = true;
}
