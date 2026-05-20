using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Dialogs;

public partial class ConfirmDialogViewModel : DialogViewModelBase<bool>
{
    [ObservableProperty]
    private string message = string.Empty;

    public ConfirmDialogViewModel(
        string title,
        string message,
        string confirmText = "确认",
        string cancelText = "取消")
    {
        Title = title;
        Message = message;
        ConfirmButtonText = confirmText;
        CancelButtonText = cancelText;
    }

    protected override void Confirm()
    {
        Result = true;
        DialogResult = true;
    }

    protected override void Cancel()
    {
        Result = false;
        DialogResult = false;
    }
}
