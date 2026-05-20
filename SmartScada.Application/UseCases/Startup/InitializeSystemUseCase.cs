using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Common;

namespace SmartScada.Application.UseCases.Startup;

public sealed class InitializeSystemUseCase
{
    private readonly ISystemRuntimeService runtimeService;
    private readonly IApplicationStateService stateService;
    private readonly ILogger<InitializeSystemUseCase> logger;

    public InitializeSystemUseCase(
        ISystemRuntimeService runtimeService,
        IApplicationStateService stateService,
        ILogger<InitializeSystemUseCase> logger)
    {
        this.runtimeService = runtimeService;
        this.stateService = stateService;
        this.logger = logger;
    }

    public async Task<Result> ExecuteAsync()
    {
        logger.LogInformation("Initializing system...");

        try
        {
            var state = await runtimeService.GetCurrentStateAsync();
            logger.LogInformation("System state: {@State}", state);

            return Result.Success();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "System initialization failed");
            return Result.Failure(ex.Message);
        }
    }
}
