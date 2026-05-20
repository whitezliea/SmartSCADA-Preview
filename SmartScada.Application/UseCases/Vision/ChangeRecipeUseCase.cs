using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;

namespace SmartScada.Application.UseCases.Vision;

public sealed class ChangeRecipeUseCase
{
    private readonly IVisionApplicationService visionService;
    private readonly ILogger<ChangeRecipeUseCase> logger;

    public ChangeRecipeUseCase(
        IVisionApplicationService visionService,
        ILogger<ChangeRecipeUseCase> logger)
    {
        this.visionService = visionService;
        this.logger = logger;
    }

    public async Task<Result> ExecuteAsync(string recipeId)
    {
        logger.LogInformation("Changing recipe to {RecipeId}", recipeId);
        return await visionService.ChangeRecipeAsync(recipeId);
    }
}
