using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Mes;
using SmartScada.Domain.Vision;
using SmartScada.Simulator.TestData;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatedProductionContextService : IProductionContextService
{
    private readonly object syncRoot = new();
    private WorkOrder? currentWorkOrder;
    private int passQuantity = DemoProductionContextSeed.InitialPassQuantity;
    private int failQuantity = DemoProductionContextSeed.InitialFailQuantity;

    public Task<WorkOrder?> GetCurrentWorkOrderAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
            return Task.FromResult(currentWorkOrder);
    }

    public Task SetCurrentWorkOrderAsync(WorkOrder workOrder, CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            currentWorkOrder = workOrder;
            passQuantity = DemoProductionContextSeed.InitialPassQuantity;
            failQuantity = DemoProductionContextSeed.InitialFailQuantity;

            if (currentWorkOrder.Status == WorkOrderStatus.Pending)
                currentWorkOrder.Start();

            currentWorkOrder.UpdateProgress(passQuantity + failQuantity);
        }

        return Task.CompletedTask;
    }

    public Task<ProductionResult> GetCurrentProductionResultAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            var workOrderNo = currentWorkOrder?.WorkOrderNo ?? "NO-WORK-ORDER";
            return Task.FromResult(new ProductionResult(
                workOrderNo,
                passQuantity,
                failQuantity,
                DateTime.UtcNow));
        }
    }

    public Task RecordInspectionResultAsync(InspectionResult result, CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            if (result.Status == InspectionStatus.Pass)
                passQuantity++;
            else if (result.Status is InspectionStatus.Fail or InspectionStatus.Error)
                failQuantity++;

            currentWorkOrder?.UpdateProgress(passQuantity + failQuantity);
        }

        return Task.CompletedTask;
    }

    public Task ResetAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            currentWorkOrder = null;
            passQuantity = DemoProductionContextSeed.InitialPassQuantity;
            failQuantity = DemoProductionContextSeed.InitialFailQuantity;
        }

        return Task.CompletedTask;
    }
}
