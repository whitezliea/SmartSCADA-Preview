using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Domain.Common;
using SmartScada.Domain.Mes;
using SmartScada.Simulator.TestData;

namespace SmartScada.Simulator.MesSimulator;

public sealed class MesSimulatorService : IMesApplicationService
{
    private readonly WorkOrder currentWorkOrder = DemoMesSeed.CreateCurrentWorkOrder();
    private readonly List<MesUploadTask> uploadTasks = new();
    private readonly List<MesApiCallLog> apiLogs = new();
    private readonly IMesUploadTaskRepository? uploadTaskRepository;
    private bool forceUploadFailure;

    public MesSimulatorService(IMesUploadTaskRepository? uploadTaskRepository = null)
    {
        this.uploadTaskRepository = uploadTaskRepository;
        ScadaLogger.Debug("MesSimulator: 初始化 MES 模拟器，加载 Demo 工单和上传任务");
        uploadTasks.AddRange(DemoMesSeed.CreateInitialUploadTasks(currentWorkOrder.WorkOrderNo));
        apiLogs.AddRange(DemoMesSeed.CreateInitialApiLogs());

        foreach (var task in uploadTasks)
            PersistUploadTask(task);
    }

    public Task<Result> TestConnectionAsync()
    {
        ScadaLogger.Debug("MesSimulator: 测试 MES 连接 → GET /health");
        if (forceUploadFailure)
        {
            AddLog("GET", "/health", 503, "MES simulator failure mode");
            return Task.FromResult(Result.Failure("MES simulator is in failure mode"));
        }

        AddLog("GET", "/health", 200, "OK");
        return Task.FromResult(Result.Success());
    }

    public Task<WorkOrder?> FetchCurrentWorkOrderAsync()
    {
        ScadaLogger.Debug($"MesSimulator: 获取当前工单 → {currentWorkOrder.WorkOrderNo}");
        AddLog("GET", "/workorders/current", 200, "OK");
        return Task.FromResult<WorkOrder?>(currentWorkOrder);
    }

    public Task<Result> UploadProductionResultAsync(ProductionResult result)
    {
        ScadaLogger.Debug($"MesSimulator: 上传生产结果 → {result.WorkOrderNo}");
        if (forceUploadFailure)
            return CreateFailedUploadResult("ProductionResult", result.WorkOrderNo, "MES simulator forced failure");

        AddLog("POST", "/production-results", 200, "Uploaded");
        return Task.FromResult(Result.Success());
    }

    public Task<Result> UploadVisionResultAsync(string workOrderNo, string resultId)
    {
        ScadaLogger.Debug($"MesSimulator: 上传视觉结果 → {resultId} (工单: {workOrderNo})");
        if (forceUploadFailure)
            return CreateFailedUploadResult("VisionResult", workOrderNo, "MES simulator forced failure");

        AddLog("POST", "/vision-results", 200, $"Uploaded {resultId}");
        return Task.FromResult(Result.Success());
    }

    public Task<Result> UploadAlarmEventAsync(string alarmId)
    {
        ScadaLogger.Debug($"MesSimulator: 上传报警事件 → {alarmId}");
        if (forceUploadFailure)
            return CreateFailedUploadResult("AlarmEvent", currentWorkOrder.WorkOrderNo, "MES simulator forced failure");

        AddLog("POST", "/alarms", 200, $"Uploaded {alarmId}");
        return Task.FromResult(Result.Success());
    }

    public Task<IReadOnlyList<MesUploadTask>> GetUploadTasksAsync()
    {
        if (uploadTaskRepository is not null)
            return uploadTaskRepository.GetRecentAsync();

        return Task.FromResult<IReadOnlyList<MesUploadTask>>(uploadTasks.ToArray());
    }

    public Task<IReadOnlyList<MesApiCallLog>> GetApiCallLogsAsync()
    {
        return Task.FromResult<IReadOnlyList<MesApiCallLog>>(apiLogs.OrderByDescending(x => x.Time).ToArray());
    }

    public Task<Result> RetryUploadAsync(string taskId)
    {
        var task = uploadTasks.FirstOrDefault(x => x.Id == taskId);
        if (task is null)
        {
            AddLog("POST", "/uploads/retry", 404, "Task not found");
            return Task.FromResult(Result.Failure("Upload task not found"));
        }

        task.Retry();
        task.CompleteSuccess();
        PersistUploadTask(task);
        AddLog("POST", $"/uploads/{taskId}/retry", 200, "Retry uploaded");
        return Task.FromResult(Result.Success());
    }

    public Task<Result> RetryFailedUploadsAsync()
    {
        foreach (var task in uploadTasks.Where(x => x.Status == MesUploadStatus.Failed))
        {
            task.Retry();
            task.CompleteSuccess();
            PersistUploadTask(task);
        }

        AddLog("POST", "/uploads/retry-failed", 200, "Retry failed tasks completed");
        return Task.FromResult(Result.Success());
    }

    public void CreateFailedUploadTask(string taskType, string error)
    {
        ScadaLogger.Debug($"MesSimulator: 创建失败上传任务 → {taskType}, 错误={error}");
        var task = new MesUploadTask($"{taskType}-{DateTime.UtcNow:HHmmss}", currentWorkOrder.WorkOrderNo);
        task.Fail(error);
        uploadTasks.Insert(0, task);
        PersistUploadTask(task);
        AddLog("POST", $"/{taskType.ToLowerInvariant()}", 500, error);
    }

    public void EnableUploadFailureMode()
    {
        forceUploadFailure = true;
        CreateFailedUploadTask("VisionResult", "MES simulator failure mode enabled");
    }

    public void DisableUploadFailureMode()
    {
        forceUploadFailure = false;
        AddLog("POST", "/mes-simulator/recover", 200, "MES simulator failure mode disabled");
    }

    private Task<Result> CreateFailedUploadResult(string taskType, string workOrderNo, string error)
    {
        AddLog("POST", $"/{taskType.ToLowerInvariant()}", 500, error);
        return Task.FromResult(Result.Failure(error));
    }

    private void PersistUploadTask(MesUploadTask task)
    {
        if (uploadTaskRepository is not null)
            _ = uploadTaskRepository.UpsertAsync(task);
    }

    private void AddLog(string method, string endpoint, int statusCode, string message)
    {
        apiLogs.Insert(0, new MesApiCallLog(
            DateTime.UtcNow,
            method,
            endpoint,
            statusCode,
            Random.Shared.Next(30, 180),
            message));
    }
}
