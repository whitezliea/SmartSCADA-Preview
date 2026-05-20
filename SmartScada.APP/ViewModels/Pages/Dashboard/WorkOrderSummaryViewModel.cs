using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class WorkOrderSummaryViewModel : ViewModelBase
{
    [ObservableProperty]
    private string workOrderNo = string.Empty;

    [ObservableProperty]
    private string productCode = string.Empty;

    [ObservableProperty]
    private string recipeName = string.Empty;

    [ObservableProperty]
    private int targetQuantity;

    [ObservableProperty]
    private int producedQuantity;

    [ObservableProperty]
    private string status = "Waiting";
}
