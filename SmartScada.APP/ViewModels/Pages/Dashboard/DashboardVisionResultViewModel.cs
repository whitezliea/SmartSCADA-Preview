using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardVisionResultViewModel : ViewModelBase
{
    [ObservableProperty]
    private string result = "None";

    [ObservableProperty]
    private string defect = "None";

    [ObservableProperty]
    private string inspectedTime = "--";
}
