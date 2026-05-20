using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Common;

namespace SmartScada.Application.UseCases.Production;

public sealed class StartProductionUseCase
{
    private readonly ISystemRuntimeService runtimeService;
    private readonly IProductionContextService productionContext;
    private readonly ILogger<StartProductionUseCase> logger;

    public StartProductionUseCase(
        ISystemRuntimeService runtimeService,
        IProductionContextService productionContext,
        ILogger<StartProductionUseCase> logger)
    {
        this.runtimeService = runtimeService;
        this.productionContext = productionContext;
        this.logger = logger;
    }

    public async Task<Result> ExecuteAsync()
    {
        logger.LogInformation("Starting production...");

        var workOrder = await productionContext.GetCurrentWorkOrderAsync();

        if (workOrder is null)
            return Result.Failure("No work order loaded");

        workOrder.Start();

        var result = await runtimeService.StartProductionAsync();

        if (result.IsSuccess)
            logger.LogInformation("Production started for WO: {WoNo}", workOrder.WorkOrderNo);

        return result;
    }
}
