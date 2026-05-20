using SmartScada.Domain.Common;
using SmartScada.Domain.Vision;

namespace SmartScada.Application.Interfaces.Vision;

public interface IVisionApplicationService
{
    Task<InspectionResult?> GetLatestResultAsync();
    Task<IReadOnlyList<InspectionResult>> GetRecentResultsAsync(int count = 10);
    Task<IReadOnlyList<Recipe>> GetRecipesAsync();
    Task<Result> ChangeRecipeAsync(string recipeId);
    Task<VisionState> GetVisionStateAsync();
    Task<Result> StartInspectionAsync();
    Task<Result> PauseInspectionAsync();
    Task<Result> StopInspectionAsync();
    Task<Result> ReconnectAsync();
    Task<Result> UploadInspectionResultAsync(string resultId);
}
