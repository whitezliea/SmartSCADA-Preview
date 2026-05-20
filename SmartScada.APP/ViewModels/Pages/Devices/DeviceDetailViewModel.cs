using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.Domain.Devices;

namespace SmartScada.App.ViewModels.Pages.Devices;

public partial class DeviceDetailViewModel : ViewModelBase
{
    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string deviceType = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private string connectionStatus = string.Empty;

    [ObservableProperty]
    private string mode = "Auto";

    [ObservableProperty]
    private string ipAddress = string.Empty;

    [ObservableProperty]
    private int port;

    /// <summary>关联 Tag 列表（按设备名前缀过滤）</summary>
    public ObservableCollection<TagItemViewModel> AssociatedTags { get; } = new();

    /// <summary>关联报警列表</summary>
    public ObservableCollection<AlarmItemViewModel> AssociatedAlarms { get; } = new();

    public void LoadFromDevice(Device device)
    {
        DeviceName = device.Name;
        DeviceType = device.Type.ToString();
        Status = device.Status.ToString();
        ConnectionStatus = device.ConnectionStatus.ToString();
        IpAddress = device.IpAddress;
        Port = device.Port;
        // Mode 暂不来自 Domain，MVP 阶段默认 Auto
        Mode = device.Status == DeviceStatus.Running ? "Auto" : "Manual";
    }
}
