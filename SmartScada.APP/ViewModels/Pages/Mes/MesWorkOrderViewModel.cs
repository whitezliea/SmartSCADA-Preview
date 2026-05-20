using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Mes;

namespace SmartScada.App.ViewModels.Pages.Mes;

public partial class MesWorkOrderViewModel : ViewModelBase
{
    [ObservableProperty]
    private string workOrderNo = string.Empty;

    [ObservableProperty]
    private string productCode = string.Empty;

    [ObservableProperty]
    private int targetQuantity;

    [ObservableProperty]
    private string recipeName = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private DateTime? startTime;

    [ObservableProperty]
    private DateTime? endTime;

    public static MesWorkOrderViewModel FromWorkOrder(WorkOrder workOrder)
    {
        return new MesWorkOrderViewModel
        {
            WorkOrderNo = workOrder.WorkOrderNo,
            ProductCode = workOrder.ProductCode,
            TargetQuantity = workOrder.TargetQuantity,
            RecipeName = workOrder.RecipeName,
            Status = workOrder.Status.ToString(),
            StartTime = workOrder.StartedAt?.ToLocalTime(),
            EndTime = workOrder.CompletedAt?.ToLocalTime()
        };
    }
}
