using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.Services.Dialogs;

public sealed class DialogStore
{
    private ViewModelBase? currentDialog;

    public ViewModelBase? CurrentDialog
    {
        get => currentDialog;
        set
        {
            currentDialog = value;
            CurrentDialogChanged?.Invoke();
        }
    }

    public bool IsOpen => currentDialog is not null;

    public event Action? CurrentDialogChanged;

    public void Close()
    {
        currentDialog = null;
        CurrentDialogChanged?.Invoke();
    }
}
