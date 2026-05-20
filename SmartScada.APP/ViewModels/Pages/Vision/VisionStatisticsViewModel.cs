using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Vision;

public partial class VisionStatisticsViewModel : ViewModelBase
{
    [ObservableProperty]
    private int totalCount;

    [ObservableProperty]
    private int okCount;

    [ObservableProperty]
    private int ngCount;
}
