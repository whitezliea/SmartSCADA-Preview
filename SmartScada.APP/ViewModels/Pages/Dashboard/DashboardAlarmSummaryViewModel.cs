using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardAlarmSummaryViewModel : ViewModelBase
{
    [ObservableProperty]
    private int criticalCount;

    [ObservableProperty]
    private int warningCount;

    [ObservableProperty]
    private string latestAlarm = "None";
}
