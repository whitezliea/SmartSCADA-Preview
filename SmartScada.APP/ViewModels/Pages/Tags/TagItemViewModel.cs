using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Tags;

namespace SmartScada.App.ViewModels.Pages.Tags;

public partial class TagItemViewModel : SelectableItemViewModelBase
{
    [ObservableProperty]
    private string tagName = string.Empty;

    [ObservableProperty]
    private object? value;

    [ObservableProperty]
    private string dataType = string.Empty;

    [ObservableProperty]
    private string quality = string.Empty;

    [ObservableProperty]
    private string source = string.Empty;

    [ObservableProperty]
    private DateTime timestamp;

    [ObservableProperty]
    private bool isWritable;

    [ObservableProperty]
    private bool alarmEnabled;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string unit = string.Empty;

    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string alarmState = "Normal";

    [ObservableProperty]
    private bool hasActiveAlarm;

    [ObservableProperty]
    private bool isRecentlyChanged;

    public string GroupName { get; }

    public string Category { get; }

    public bool HasQualityIssue => !Quality.Equals("Good", StringComparison.OrdinalIgnoreCase);

    public bool IsCommandTag => TagName.Contains("Command", StringComparison.OrdinalIgnoreCase)
        || TagName.EndsWith("Start", StringComparison.OrdinalIgnoreCase)
        || TagName.EndsWith("Stop", StringComparison.OrdinalIgnoreCase)
        || TagName.EndsWith("Reset", StringComparison.OrdinalIgnoreCase);

    public bool IsProcessTag => TagName.Contains("Temperature", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Pressure", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Speed", StringComparison.OrdinalIgnoreCase)
        || GroupName.Equals("Process", StringComparison.OrdinalIgnoreCase);

    public bool IsDeviceStateTag => GroupName.Equals("Machine", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Running", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Ready", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("AutoMode", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Heartbeat", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("Status", StringComparison.OrdinalIgnoreCase)
        || TagName.Contains("State", StringComparison.OrdinalIgnoreCase);

    public bool IsImportant => HasActiveAlarm
        || HasQualityIssue
        || AlarmEnabled
        || IsDeviceStateTag
        || TagName.Contains("Heartbeat", StringComparison.OrdinalIgnoreCase);

    public string StatusText
    {
        get
        {
            if (HasActiveAlarm)
                return "报警中";

            if (HasQualityIssue)
                return "质量异常";

            if (IsRecentlyChanged)
                return "最近变化";

            if (IsWritable)
                return "可写命令";

            if (AlarmEnabled)
                return "报警点";

            return "正常";
        }
    }

    public int StatusPriority
    {
        get
        {
            if (HasActiveAlarm)
                return 0;

            if (HasQualityIssue)
                return 1;

            if (IsRecentlyChanged)
                return 2;

            if (IsWritable)
                return 3;

            if (AlarmEnabled)
                return 4;

            return 5;
        }
    }

    public string AlarmBadge => AlarmEnabled ? "报警点" : "非报警";

    public string WritableBadge => IsWritable ? "可写" : "只读";

    public TagItemViewModel(Tag tag, bool hasActiveAlarm = false, bool isRecentlyChanged = false)
    {
        Id = tag.Id.Value;
        TagName = tag.Name;
        DisplayName = tag.DisplayName;
        Value = tag.CurrentValue.Value;
        DataType = tag.DataType.ToString();
        Quality = tag.Quality.ToString();
        Source = tag.Source.ToString();
        Timestamp = tag.CurrentValue.Timestamp.ToLocalTime();
        IsWritable = tag.IsWritable;
        AlarmEnabled = tag.AlarmEnabled;
        DeviceName = ResolveDeviceName(tag.Name, tag.Source);
        Address = ResolveAddress(tag.Name);
        Unit = ResolveUnit(tag.Name);
        HasActiveAlarm = hasActiveAlarm;
        AlarmState = hasActiveAlarm ? "Active" : "Normal";
        IsRecentlyChanged = isRecentlyChanged;
        GroupName = ResolveGroupName(tag.Name);
        Category = ResolveCategory();
    }

    private static string ResolveGroupName(string tagName)
    {
        var dotIndex = tagName.IndexOf('.');
        return dotIndex > 0 ? tagName[..dotIndex] : "General";
    }

    private string ResolveCategory()
    {
        if (HasActiveAlarm || AlarmEnabled)
            return "报警";

        if (IsCommandTag || IsWritable)
            return "命令";

        if (IsProcessTag)
            return "过程";

        if (IsDeviceStateTag)
            return "设备状态";

        return "普通";
    }

    private static string ResolveDeviceName(string tagName, TagSource source)
    {
        var dotIndex = tagName.IndexOf('.');
        if (dotIndex > 0)
        {
            return tagName[..dotIndex];
        }

        return source.ToString();
    }

    private static string ResolveAddress(string tagName)
    {
        return tagName switch
        {
            "Line.Speed" => "DB1.DBD0",
            "Process.Pressure" or "Pressure.Value" => "DB1.DBD8",
            "Process.Temperature" => "DB1.DBD16",
            "Conveyor01.Speed" => "DB10.DBD0",
            "Conveyor01.Running" => "DB10.DBX4.0",
            "Conveyor01.Fault" => "DB10.DBX4.1",
            _ => "Demo.Mapping"
        };
    }

    private static string ResolveUnit(string tagName)
    {
        return tagName switch
        {
            "Line.Speed" or "Conveyor01.Speed" => "m/s",
            "Process.Pressure" or "Pressure.Value" => "MPa",
            "Process.Temperature" => "℃",
            _ => string.Empty
        };
    }
}
