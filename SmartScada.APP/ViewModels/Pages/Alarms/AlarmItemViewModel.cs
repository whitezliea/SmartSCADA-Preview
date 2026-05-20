using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Alarms;

namespace SmartScada.App.ViewModels.Pages.Alarms;

public partial class AlarmItemViewModel : SelectableItemViewModelBase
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

    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string alarmName = string.Empty;

    [ObservableProperty]
    private string description = string.Empty;

    [ObservableProperty]
    private string triggerValue = string.Empty;

    [ObservableProperty]
    private string threshold = string.Empty;

    [ObservableProperty]
    private string ackUser = "-";

    [ObservableProperty]
    private DateTime? acknowledgedAt;

    [ObservableProperty]
    private DateTime? clearTime;

    [ObservableProperty]
    private string mesUploadStatus = "Pending";

    public AlarmItemViewModel(Alarm alarm)
    {
        Id = alarm.Id.Value;
        AlarmId = alarm.Id.Value;
        TagName = alarm.TagName;
        DisplayName = alarm.TagName;
        Level = alarm.Level.ToString();
        Status = alarm.Status.ToString();
        Message = alarm.Message;
        RaisedAt = alarm.RaisedAt.ToLocalTime();
        DeviceName = ResolveDeviceName(alarm.TagName);
        AlarmName = ResolveAlarmName(alarm);
        Description = alarm.Message;
        TriggerValue = ResolveTriggerValue(alarm.TagName);
        Threshold = ResolveThreshold(alarm.TagName);
        AckUser = alarm.AcknowledgedBy ?? "-";
        AcknowledgedAt = alarm.AcknowledgedAt?.ToLocalTime();
        ClearTime = alarm.ClearedAt?.ToLocalTime();
        MesUploadStatus = alarm.Status == AlarmStatus.Cleared ? "Uploaded" : "Pending";
    }

    private static string ResolveDeviceName(string tagName)
    {
        var dotIndex = tagName.IndexOf('.');
        return dotIndex > 0 ? tagName[..dotIndex] : tagName;
    }

    private static string ResolveAlarmName(Alarm alarm)
    {
        if (alarm.TagName.Equals("Conveyor01.Fault", StringComparison.OrdinalIgnoreCase))
        {
            return "Motor Overload";
        }

        if (alarm.TagName.Contains("Pressure", StringComparison.OrdinalIgnoreCase))
        {
            return "Pressure High";
        }

        if (alarm.TagName.Contains("Temperature", StringComparison.OrdinalIgnoreCase))
        {
            return "Temperature High";
        }

        return alarm.Message;
    }

    private static string ResolveTriggerValue(string tagName)
    {
        return tagName switch
        {
            "Conveyor01.Fault" => "True",
            "Process.Pressure" => "0.18",
            "Process.Temperature" => "85.0",
            _ => "-"
        };
    }

    private static string ResolveThreshold(string tagName)
    {
        return tagName switch
        {
            "Conveyor01.Fault" => "True",
            "Process.Pressure" => "< 0.2 MPa",
            "Process.Temperature" => "> 80 ℃",
            _ => "-"
        };
    }
}
