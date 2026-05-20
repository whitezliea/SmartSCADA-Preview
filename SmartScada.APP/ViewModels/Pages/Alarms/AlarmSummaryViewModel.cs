using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Alarms;

public partial class AlarmSummaryViewModel : ViewModelBase
{
    [ObservableProperty]
    private int activeCount;

    [ObservableProperty]
    private int acknowledgedCount;

    [ObservableProperty]
    private int criticalCount;

    [ObservableProperty]
    private int warningCount;

    [ObservableProperty]
    private int infoCount;
}
