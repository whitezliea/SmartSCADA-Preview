using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Devices;

namespace SmartScada.App.ViewModels.Pages.Devices;

public partial class DeviceListItemViewModel : SelectableItemViewModelBase
{
    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string deviceType = string.Empty;

    [ObservableProperty]
    private string status = "Offline";

    [ObservableProperty]
    private string ipAddress = string.Empty;

    [ObservableProperty]
    private DateTime lastHeartbeat;

    public DeviceListItemViewModel(Device device)
    {
        Id = device.Id.Value;
        DeviceName = device.Name;
        DisplayName = device.Name;
        DeviceType = device.Type.ToString();
        Status = device.Status.ToString();
        IpAddress = device.IpAddress;
        LastHeartbeat = device.LastHeartbeat;
    }
}
