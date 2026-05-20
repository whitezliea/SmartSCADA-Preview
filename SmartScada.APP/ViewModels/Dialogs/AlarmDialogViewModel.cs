using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Models.Enums;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Dialogs;

public partial class AlarmDialogViewModel : DialogViewModelBase<AlarmDialogResult>
{
    [ObservableProperty]
    private string alarmId = string.Empty;

    [ObservableProperty]
    private string alarmName = string.Empty;

    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string alarmLevel = "Critical";

    [ObservableProperty]
    private DateTime occurTime;

    [ObservableProperty]
    private string message = string.Empty;

    public string OccurTimeText => OccurTime.ToLocalTime().ToString("HH:mm:ss");

    public AlarmDialogViewModel(
        string alarmId,
        string alarmName,
        string deviceName,
        string alarmLevel,
        DateTime occurTime,
        string message)
    {
        Title = "Critical Alarm";
        AlarmId = alarmId;
        AlarmName = alarmName;
        DeviceName = deviceName;
        AlarmLevel = alarmLevel;
        OccurTime = occurTime;
        Message = message;
        ConfirmButtonText = "确认报警";
        CancelButtonText = "关闭";
    }

    public AlarmDialogViewModel(string alarmId, string alarmMessage)
        : this(alarmId, alarmMessage, "-", "Critical", DateTime.Now, alarmMessage)
    {
    }

    partial void OnOccurTimeChanged(DateTime value)
    {
        OnPropertyChanged(nameof(OccurTimeText));
    }

    [RelayCommand]
    private void Acknowledge()
    {
        Result = AlarmDialogResult.Acknowledge;
        DialogResult = true;
    }

    [RelayCommand]
    private void ViewDetail()
    {
        Result = AlarmDialogResult.ViewDetail;
        DialogResult = true;
    }

    [RelayCommand]
    private void Close()
    {
        Result = AlarmDialogResult.Close;
        DialogResult = false;
    }

    protected override void Confirm()
    {
        Acknowledge();
    }

    protected override void Cancel()
    {
        Close();
    }
}
