using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Common;
using SmartScada.Domain.Mes;

namespace SmartScada.Application.UseCases.Production;

public sealed class FetchWorkOrderUseCase
{
    private readonly IMesApplicationService mesService;
    private readonly IProductionContextService productionContext;

    public FetchWorkOrderUseCase(
        IMesApplicationService mesService,
        IProductionContextService productionContext)
    {
        this.mesService = mesService;
        this.productionContext = productionContext;
    }

    public async Task<Result<WorkOrder>> ExecuteAsync()
    {
        var workOrder = await mesService.FetchCurrentWorkOrderAsync();

        if (workOrder is null)
            return Result<WorkOrder>.Failure("No work order available");

        await productionContext.SetCurrentWorkOrderAsync(workOrder);
        return Result<WorkOrder>.Success(workOrder);
    }
}
