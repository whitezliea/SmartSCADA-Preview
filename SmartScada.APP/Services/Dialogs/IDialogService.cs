namespace SmartScada.App.Services.Dialogs;

using SmartScada.App.Models.Enums;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);
    Task ShowMessageAsync(string title, string message);
    Task ShowAlarmAsync(string alarmId);
    Task<AlarmDialogResult> ShowCriticalAlarmAsync(
        string alarmId,
        string alarmName,
        string deviceName,
        string alarmLevel,
        DateTime occurTime,
        string message);
}
