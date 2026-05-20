using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardMetricViewModel : ViewModelBase
{
    [ObservableProperty]
    private string label = string.Empty;

    [ObservableProperty]
    private string value = string.Empty;
}
