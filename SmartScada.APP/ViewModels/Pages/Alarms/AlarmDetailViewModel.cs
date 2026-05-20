using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Alarms;

namespace SmartScada.App.ViewModels.Pages.Alarms;

public partial class AlarmDetailViewModel : ViewModelBase
{
    [ObservableProperty]
    private string alarmId = string.Empty;

    [ObservableProperty]
    private string tagName = string.Empty;

    [ObservableProperty]
    private string level = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private string message = string.Empty;

    [ObservableProperty]
    private DateTime raisedAt;

    public void LoadFromAlarm(Alarm alarm)
    {
        AlarmId = alarm.Id.Value;
        TagName = alarm.TagName;
        Level = alarm.Level.ToString();
        Status = alarm.Status.ToString();
        Message = alarm.Message;
        RaisedAt = alarm.RaisedAt.ToLocalTime();
    }
}
