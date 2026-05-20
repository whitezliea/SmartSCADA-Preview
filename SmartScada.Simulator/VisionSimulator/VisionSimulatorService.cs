using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;
using SmartScada.Domain.Vision;
using SmartScada.Simulator.TestData;

namespace SmartScada.Simulator.VisionSimulator;

public sealed class VisionSimulatorService : IVisionApplicationService
{
    private readonly List<Recipe> recipes = new(DemoVisionSeed.CreateRecipes());
    private readonly List<InspectionResult> recentResults = new(DemoVisionSeed.CreateInitialResults());
    private VisionState state = VisionState.Ready;
    private string currentRecipeId = DemoVisionSeed.DefaultRecipeId;
    private int sequence = 3;

    public VisionSimulatorService()
    {
        ScadaLogger.Debug("VisionSimulator: 初始化视觉模拟器，加载 Demo Recipe 和检测结果");
    }

    public Task<InspectionResult?> GetLatestResultAsync() =>
        Task.FromResult<InspectionResult?>(recentResults.OrderByDescending(x => x.InspectedAt).FirstOrDefault());

    public Task<IReadOnlyList<InspectionResult>> GetRecentResultsAsync(int count = 10) =>
        Task.FromResult<IReadOnlyList<InspectionResult>>(
            recentResults.OrderByDescending(x => x.InspectedAt).Take(count).ToArray());

    public Task<IReadOnlyList<Recipe>> GetRecipesAsync() =>
        Task.FromResult<IReadOnlyList<Recipe>>(recipes.ToArray());

    public Task<Result> ChangeRecipeAsync(string recipeId)
    {
        ScadaLogger.Debug($"VisionSimulator: 切换 Recipe → {recipeId}");
        if (recipes.All(x => x.Id != recipeId))
        {
            return Task.FromResult(Result.Failure("Recipe not found"));
        }

        currentRecipeId = recipeId;
        return Task.FromResult(Result.Success());
    }

    public Task<VisionState> GetVisionStateAsync() =>
        Task.FromResult(state);

    public Task<Result> StartInspectionAsync()
    {
        ScadaLogger.Debug("VisionSimulator: 启动检测 → Running");
        state = VisionState.Running;
        AddSimulatedResult();
        return Task.FromResult(Result.Success());
    }

    public Task<Result> PauseInspectionAsync()
    {
        ScadaLogger.Debug("VisionSimulator: 暂停检测 → Paused");
        state = VisionState.Paused;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> StopInspectionAsync()
    {
        ScadaLogger.Debug("VisionSimulator: 停止检测 → Idle");
        state = VisionState.Idle;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> ReconnectAsync()
    {
        ScadaLogger.Debug("VisionSimulator: 重连视觉系统 → Ready");
        state = VisionState.Ready;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> UploadInspectionResultAsync(string resultId)
    {
        return recentResults.Any(x => x.Id == resultId)
            ? Task.FromResult(Result.Success())
            : Task.FromResult(Result.Failure("Inspection result not found"));
    }

    public Task<Result> GenerateInspectionResultAsync(InspectionStatus status, string? defectType = null)
    {
        ScadaLogger.Debug($"VisionSimulator: 生成模拟检测结果 → {status}{(defectType is not null ? $" (缺陷: {defectType})" : "")}");
        sequence++;
        state = VisionState.Running;

        var isNg = status == InspectionStatus.Fail;
        var defects = isNg
            ? new[] { new DefectInfo(defectType ?? "Scratch", defectType ?? "Scratch", "X:24,Y:32", 0.872) }
            : Array.Empty<DefectInfo>();

        recentResults.Insert(0, new InspectionResult(
            $"SIM-VISION-{sequence:000}",
            currentRecipeId,
            status,
            DateTime.UtcNow,
            defects,
            isNg ? 3420 : 3180));

        return Task.FromResult(Result.Success());
    }

    private void AddSimulatedResult()
    {
        sequence++;
        var isNg = sequence % 4 == 0;
        var defects = isNg
            ? new[] { new DefectInfo("Scratch", "Scratch", "X:18,Y:34", 0.871) }
            : Array.Empty<DefectInfo>();

        recentResults.Insert(0, new InspectionResult(
            $"SIM-VISION-{sequence:000}",
            currentRecipeId,
            isNg ? InspectionStatus.Fail : InspectionStatus.Pass,
            DateTime.UtcNow,
            defects,
            isNg ? 3400 : 3180));
    }
}
