using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class ProductionSummaryViewModel : ViewModelBase
{
    [ObservableProperty]
    private string label = string.Empty;

    [ObservableProperty]
    private int passCount;

    [ObservableProperty]
    private int failCount;

    [ObservableProperty]
    private double yieldValue;
}
