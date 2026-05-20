using CommunityToolkit.Mvvm.ComponentModel;

namespace SmartScada.App.ViewModels.Base;

public abstract partial class ValidatableViewModelBase : ObservableValidator
{
    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool hasUnsavedChanges;

    public bool CanSubmit => !HasErrors && !IsBusy;

    protected void MarkChanged()
    {
        HasUnsavedChanges = true;
    }

    protected void MarkSaved()
    {
        HasUnsavedChanges = false;
    }
}
