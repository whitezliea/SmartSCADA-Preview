using SmartScada.App.ViewModels.Dialogs;
using SmartScada.App.Models.Enums;

namespace SmartScada.App.Services.Dialogs;

public sealed class DialogService : IDialogService
{
    private readonly DialogStore dialogStore;

    public DialogService(DialogStore dialogStore)
    {
        this.dialogStore = dialogStore;
    }

    public Task<bool> ConfirmAsync(string title, string message)
    {
        return ConfirmAsync(title, message, "确认", "取消");
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        var dialog = new ConfirmDialogViewModel(title, message, confirmText, cancelText);
        dialogStore.CurrentDialog = dialog;

        var tcs = new TaskCompletionSource<bool>();
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(dialog.DialogResult) || dialog.DialogResult is null)
            {
                return;
            }

            dialogStore.Close();
            tcs.TrySetResult(dialog.Result);
        };

        return tcs.Task;
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new MessageDialogViewModel(title, message);
        dialogStore.CurrentDialog = dialog;

        var tcs = new TaskCompletionSource<bool>();
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(dialog.DialogResult) || dialog.DialogResult is null)
            {
                return;
            }

            dialogStore.Close();
            tcs.TrySetResult(true);
        };

        await tcs.Task;
    }

    public Task ShowAlarmAsync(string alarmId)
    {
        return ShowMessageAsync("报警详情", $"报警编号：{alarmId}");
    }

    public Task<AlarmDialogResult> ShowCriticalAlarmAsync(
        string alarmId,
        string alarmName,
        string deviceName,
        string alarmLevel,
        DateTime occurTime,
        string message)
    {
        var dialog = new AlarmDialogViewModel(
            alarmId,
            alarmName,
            deviceName,
            alarmLevel,
            occurTime,
            message);

        dialogStore.CurrentDialog = dialog;

        var tcs = new TaskCompletionSource<AlarmDialogResult>();
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(dialog.DialogResult) || dialog.DialogResult is null)
            {
                return;
            }

            dialogStore.Close();
            tcs.TrySetResult(dialog.Result);
        };

        return tcs.Task;
    }
}
