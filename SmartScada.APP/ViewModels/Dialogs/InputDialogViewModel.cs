using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Dialogs;

public partial class InputDialogViewModel : DialogViewModelBase<string>
{
    [ObservableProperty]
    private string message = string.Empty;

    [ObservableProperty]
    private string inputText = string.Empty;

    [ObservableProperty]
    private string placeholder = string.Empty;

    public InputDialogViewModel(string title, string message, string placeholder = "")
    {
        Title = title;
        Message = message;
        Placeholder = placeholder;
    }

    protected override void Confirm()
    {
        Result = InputText;
        DialogResult = true;
    }

    protected override void Cancel()
    {
        Result = null;
        DialogResult = false;
    }
}
