using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardDeviceStatusViewModel : ViewModelBase
{
    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private string description = string.Empty;
}
