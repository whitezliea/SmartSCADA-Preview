using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Dialogs;

public partial class MessageDialogViewModel : DialogViewModelBase<bool>
{
    [ObservableProperty]
    private string message = string.Empty;

    public MessageDialogViewModel(string title, string message)
    {
        Title = title;
        Message = message;
        ConfirmButtonText = "确定";
        CanCancel = false;
    }

    protected override void Confirm()
    {
        Result = true;
        DialogResult = true;
    }
}
