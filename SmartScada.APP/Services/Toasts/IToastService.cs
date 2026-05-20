using SmartScada.App.Models.Enums;

namespace SmartScada.App.Services.Toasts;

public interface IToastService
{
    void ShowInfo(string message);
    void ShowSuccess(string message);
    void ShowWarning(string message);
    void ShowError(string message);
}
