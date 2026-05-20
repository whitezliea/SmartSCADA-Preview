using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Common;

namespace SmartScada.Application.UseCases.Production;

public sealed class StopProductionUseCase
{
    private readonly ISystemRuntimeService runtimeService;
    private readonly ILogger<StopProductionUseCase> logger;

    public StopProductionUseCase(
        ISystemRuntimeService runtimeService,
        ILogger<StopProductionUseCase> logger)
    {
        this.runtimeService = runtimeService;
        this.logger = logger;
    }

    public async Task<Result> ExecuteAsync()
    {
        logger.LogInformation("Stopping production...");

        var result = await runtimeService.StopProductionAsync();

        if (result.IsSuccess)
            logger.LogInformation("Production stopped");

        return result;
    }
}
