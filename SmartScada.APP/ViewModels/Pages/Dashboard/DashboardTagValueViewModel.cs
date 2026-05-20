using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardTagValueViewModel : ViewModelBase
{
    [ObservableProperty]
    private string tagName = string.Empty;

    [ObservableProperty]
    private string value = string.Empty;

    [ObservableProperty]
    private string unit = string.Empty;

    [ObservableProperty]
    private string quality = "Good";
}
