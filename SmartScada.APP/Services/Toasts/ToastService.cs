using SmartScada.App.Models.Enums;
using SmartScada.App.Models.Presentation;

namespace SmartScada.App.Services.Toasts;

public sealed class ToastService : IToastService
{
    private readonly ToastStore toastStore;

    public ToastService(ToastStore toastStore)
    {
        this.toastStore = toastStore;
    }

    public void ShowInfo(string message) => Show(message, ToastLevel.Info);
    public void ShowSuccess(string message) => Show(message, ToastLevel.Success);
    public void ShowWarning(string message) => Show(message, ToastLevel.Warning);
    public void ShowError(string message) => Show(message, ToastLevel.Error);

    private void Show(string message, ToastLevel level)
    {
        var toast = new ToastMessage
        {
            Message = message,
            Level = level
        };

        toastStore.Add(toast);
    }
}
