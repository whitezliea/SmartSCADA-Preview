using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SmartScada.App.ViewModels.Base;

public abstract partial class DialogViewModelBase<TResult> : ViewModelBase
{
    [ObservableProperty]
    private bool? dialogResult;

    [ObservableProperty]
    private TResult? result;

    [ObservableProperty]
    private string confirmButtonText = "确认";

    [ObservableProperty]
    private string cancelButtonText = "取消";

    [ObservableProperty]
    private bool canCancel = true;

    [RelayCommand]
    protected virtual void Confirm()
    {
        DialogResult = true;
    }

    [RelayCommand]
    protected virtual void Cancel()
    {
        DialogResult = false;
    }
}
