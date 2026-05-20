using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Vision;

namespace SmartScada.Application.UseCases.Vision;

public sealed class HandleInspectionResultUseCase : IInspectionResultWorkflowService
{
    private readonly IProductionContextService productionContext;
    private readonly IMesUploadQueueService mesUploadQueueService;
    private readonly IAlarmCommandService alarmCommandService;
    private readonly IAppRuntimeLogService logService;
    private readonly object syncRoot = new();
    private readonly HashSet<string> processedResultIds = new(StringComparer.OrdinalIgnoreCase);

    public HandleInspectionResultUseCase(
        IProductionContextService productionContext,
        IMesUploadQueueService mesUploadQueueService,
        IAlarmCommandService alarmCommandService,
        IAppRuntimeLogService logService)
    {
        this.productionContext = productionContext;
        this.mesUploadQueueService = mesUploadQueueService;
        this.alarmCommandService = alarmCommandService;
        this.logService = logService;
    }

    public async Task<Result> HandleInspectionResultAsync(
        InspectionResult result,
        CancellationToken cancellationToken = default)
    {
        if (IsAlreadyProcessed(result.Id))
            return Result.Success();

        await productionContext.RecordInspectionResultAsync(result, cancellationToken);

        var workOrder = await productionContext.GetCurrentWorkOrderAsync(cancellationToken);
        if (workOrder is not null)
        {
            await mesUploadQueueService.EnqueueAsync(
                new MesUploadRequest(
                    "VisionResult",
                    workOrder.WorkOrderNo,
                    result.Id,
                    $"{{\"resultId\":\"{result.Id}\",\"recipeId\":\"{result.RecipeId}\",\"status\":\"{result.Status}\"}}"),
                cancellationToken);
        }
        else
        {
            logService.LogWarning(
                LogModule.Vision,
                $"Vision result {result.Id} was recorded, but MES upload was skipped because no current work order exists.");
        }

        if (result.Status is InspectionStatus.Fail or InspectionStatus.Error)
            await RaiseVisionAlarmAsync(result, cancellationToken);
        else if (result.Status == InspectionStatus.Pass)
            logService.LogInfo(LogModule.Vision, $"Vision OK: {result.Id}, Recipe={result.RecipeId}");

        return Result.Success();
    }

    private async Task RaiseVisionAlarmAsync(
        InspectionResult result,
        CancellationToken cancellationToken)
    {
        var defect = result.Defects.FirstOrDefault();
        var defectText = defect is null
            ? "Unknown defect"
            : $"{defect.DefectCode} - {defect.Description}";

        var alarmResult = await alarmCommandService.RaiseAlarmAsync(
            source: "Vision",
            alarmCode: "ALM-VISION-NG",
            level: AlarmLevel.Warning,
            message: $"Vision inspection NG: ResultId={result.Id}, Defect={defectText}",
            tagName: "Vision.Result",
            deviceId: "VISION-001");

        if (alarmResult.IsFailure || alarmResult.Value is null)
        {
            logService.LogWarning(
                LogModule.Vision,
                $"Failed to raise vision NG alarm: {result.Id}",
                alarmResult.Error);
            return;
        }

        logService.LogWarning(
            LogModule.Vision,
            $"Vision NG workflow completed: ResultId={result.Id}, AlarmId={alarmResult.Value.Id.Value}");
    }

    private bool IsAlreadyProcessed(string resultId)
    {
        lock (syncRoot)
            return !processedResultIds.Add(resultId);
    }
}
