using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Mes;

namespace SmartScada.Infrastructure.Mes;

public sealed class MesUploadQueueService : IMesUploadQueueService, IMesUploadQueueDiagnostics
{
    private readonly IMesUploadTaskRepository taskRepository;
    private readonly IMesApplicationService mesService;
    private readonly IRuntimeEventBus runtimeEventBus;
    private readonly ILogger<MesUploadQueueService>? logger;
    private readonly ConcurrentQueue<MesUploadRequest> pendingRequests = new();
    private readonly SemaphoreSlim uploadLock = new(1, 1);

    public MesUploadQueueService(
        IMesUploadTaskRepository taskRepository,
        IMesApplicationService mesService,
        IRuntimeEventBus runtimeEventBus,
        ILogger<MesUploadQueueService>? logger = null)
    {
        this.taskRepository = taskRepository;
        this.mesService = mesService;
        this.runtimeEventBus = runtimeEventBus;
        this.logger = logger;
    }

    public async Task EnqueueAsync(
        MesUploadRequest request,
        CancellationToken cancellationToken = default)
    {
        var task = CreateTask(request);
        var existing = await taskRepository.GetByBusinessKeyAsync(task.TaskType, task.BusinessKey, cancellationToken);
        if (existing?.Status == MesUploadStatus.Success)
        {
            await PublishChangedAsync(existing, request, cancellationToken);
            return;
        }

        if (existing is null)
        {
            await taskRepository.UpsertAsync(task, cancellationToken);
            await PublishChangedAsync(task, request, cancellationToken);
        }
        else
        {
            await PublishChangedAsync(existing, request, cancellationToken);
        }

        pendingRequests.Enqueue(request);
        _ = ProcessPendingAsync(CancellationToken.None);
    }

    public async Task RetryPendingAsync(CancellationToken cancellationToken = default)
    {
        var dueTasks = await taskRepository.GetDueTasksAsync(DateTime.UtcNow, 100, cancellationToken);
        foreach (var task in dueTasks)
        {
            if (!CanUpload(task.TaskType))
                continue;

            pendingRequests.Enqueue(new MesUploadRequest(
                task.TaskType,
                task.WorkOrderNo,
                task.BusinessKey,
                task.PayloadJson));
        }

        await ProcessPendingAsync(cancellationToken);
    }

    public async Task RetryTaskAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(taskId))
            return;

        var recentTasks = await taskRepository.GetRecentAsync(1000, cancellationToken);
        var task = recentTasks.FirstOrDefault(x => string.Equals(x.Id, taskId, StringComparison.OrdinalIgnoreCase));
        if (task is null || task.Status is MesUploadStatus.Success or MesUploadStatus.DeadLetter || !CanUpload(task.TaskType))
            return;

        pendingRequests.Enqueue(new MesUploadRequest(
            task.TaskType,
            task.WorkOrderNo,
            task.BusinessKey,
            task.PayloadJson));

        await ProcessPendingAsync(cancellationToken);
    }

    public async Task<MesUploadQueueSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var recentTasks = await taskRepository.GetRecentAsync(500, cancellationToken);
        return new MesUploadQueueSnapshot
        {
            PendingCount = pendingRequests.Count + recentTasks.Count(x => x.Status is MesUploadStatus.Pending or MesUploadStatus.Retrying),
            UploadingCount = recentTasks.Count(x => x.Status == MesUploadStatus.Uploading),
            FailedCount = recentTasks.Count(x => x.Status == MesUploadStatus.Failed),
            SucceededCount = recentTasks.Count(x => x.Status == MesUploadStatus.Success),
            DeadLetterCount = recentTasks.Count(x => x.Status == MesUploadStatus.DeadLetter),
            RetryCount = recentTasks.Sum(x => x.RetryCount),
            LastError = recentTasks
                .Where(x => !string.IsNullOrWhiteSpace(x.ErrorMessage))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.ErrorMessage)
                .FirstOrDefault() ?? string.Empty
        };
    }

    private async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        if (!await uploadLock.WaitAsync(0, cancellationToken))
            return;

        try
        {
            while (pendingRequests.TryDequeue(out var request))
                await UploadRequestAsync(request, cancellationToken);
        }
        finally
        {
            uploadLock.Release();
        }
    }

    private async Task UploadRequestAsync(
        MesUploadRequest request,
        CancellationToken cancellationToken)
    {
        var task = await taskRepository.GetByBusinessKeyAsync(
                       request.TaskType,
                       request.BusinessKey,
                       cancellationToken)
                   ?? CreateTask(request);

        if (task.Status is MesUploadStatus.Success or MesUploadStatus.DeadLetter)
        {
            await PublishChangedAsync(task, request, cancellationToken);
            return;
        }

        task.StartUpload(DateTime.UtcNow);
        await taskRepository.UpsertAsync(task, cancellationToken);
        await PublishChangedAsync(task, request, cancellationToken);

        try
        {
            var result = request.TaskType switch
            {
                "VisionResult" => await mesService.UploadVisionResultAsync(request.WorkOrderNo, request.BusinessKey),
                "AlarmEvent" => await mesService.UploadAlarmEventAsync(request.BusinessKey),
                "ProductionResult" => await mesService.UploadProductionResultAsync(ParseProductionResult(request)),
                _ => throw new InvalidOperationException($"Unsupported MES upload task type '{request.TaskType}'.")
            };

            if (result.IsSuccess)
                task.CompleteSuccess(DateTime.UtcNow);
            else
                task.FailAndScheduleRetry(result.Error ?? "MES upload failed.", DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "MES upload task failed: {TaskType} {BusinessKey}", request.TaskType, request.BusinessKey);
            task.FailAndScheduleRetry(ex.Message, DateTime.UtcNow);
        }

        await taskRepository.UpsertAsync(task, cancellationToken);
        await PublishChangedAsync(task, request, cancellationToken);
    }

    private static bool CanUpload(string taskType) =>
        taskType is "VisionResult" or "AlarmEvent" or "ProductionResult";

    private static MesUploadTask CreateTask(MesUploadRequest request)
    {
        var businessKey = string.IsNullOrWhiteSpace(request.BusinessKey)
            ? "Unknown"
            : request.BusinessKey.Replace(' ', '-');

        return new MesUploadTask(
            $"{request.TaskType}-{businessKey}",
            request.WorkOrderNo,
            request.TaskType,
            request.BusinessKey,
            request.PayloadJson);
    }

    private static ProductionResult ParseProductionResult(MesUploadRequest request)
    {
        try
        {
            using var document = JsonDocument.Parse(request.PayloadJson);
            var root = document.RootElement;
            var workOrderNo = root.TryGetProperty("workOrderNo", out var workOrderProperty)
                ? workOrderProperty.GetString() ?? request.WorkOrderNo
                : request.WorkOrderNo;
            var passQuantity = root.TryGetProperty("passQuantity", out var passProperty)
                ? passProperty.GetInt32()
                : 0;
            var failQuantity = root.TryGetProperty("failQuantity", out var failProperty)
                ? failProperty.GetInt32()
                : 0;
            var recordedAt = root.TryGetProperty("recordedAt", out var recordedAtProperty) &&
                             recordedAtProperty.TryGetDateTime(out var parsedRecordedAt)
                ? parsedRecordedAt
                : DateTime.UtcNow;

            return new ProductionResult(workOrderNo, passQuantity, failQuantity, recordedAt);
        }
        catch (JsonException)
        {
            return new ProductionResult(request.WorkOrderNo, 0, 0, DateTime.UtcNow);
        }
    }

    private ValueTask PublishChangedAsync(
        MesUploadTask task,
        MesUploadRequest request,
        CancellationToken cancellationToken) =>
        runtimeEventBus.PublishAsync(
            new MesUploadChangedEvent(
                task.Id,
                request.TaskType,
                request.WorkOrderNo,
                request.BusinessKey,
                task.Status.ToString(),
                DateTime.UtcNow),
            cancellationToken);
}
