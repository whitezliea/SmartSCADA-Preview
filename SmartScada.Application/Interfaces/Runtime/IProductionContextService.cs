using SmartScada.Domain.Mes;
using SmartScada.Domain.Vision;

namespace SmartScada.Application.Interfaces.Runtime;

public interface IProductionContextService
{
    Task<WorkOrder?> GetCurrentWorkOrderAsync(CancellationToken cancellationToken = default);
    Task SetCurrentWorkOrderAsync(WorkOrder workOrder, CancellationToken cancellationToken = default);
    Task<ProductionResult> GetCurrentProductionResultAsync(CancellationToken cancellationToken = default);
    Task RecordInspectionResultAsync(InspectionResult result, CancellationToken cancellationToken = default);
    Task ResetAsync(CancellationToken cancellationToken = default);
}
