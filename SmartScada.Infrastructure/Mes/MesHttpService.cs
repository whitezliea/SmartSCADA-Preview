using SmartScada.Application.Interfaces.Mes;
using SmartScada.Domain.Common;
using SmartScada.Domain.Mes;

namespace SmartScada.Infrastructure.Mes;

public sealed class MesHttpService : IMesApplicationService
{
    public Task<Result> TestConnectionAsync() =>
        Task.FromResult(Result.Success());

    public Task<WorkOrder?> FetchCurrentWorkOrderAsync() =>
        Task.FromResult<WorkOrder?>(null);

    public Task<Result> UploadProductionResultAsync(ProductionResult result) =>
        Task.FromResult(Result.Success());

    public Task<Result> UploadVisionResultAsync(string workOrderNo, string resultId) =>
        Task.FromResult(Result.Success());

    public Task<Result> UploadAlarmEventAsync(string alarmId) =>
        Task.FromResult(Result.Success());

    public Task<IReadOnlyList<MesUploadTask>> GetUploadTasksAsync() =>
        Task.FromResult<IReadOnlyList<MesUploadTask>>(Array.Empty<MesUploadTask>());

    public Task<IReadOnlyList<MesApiCallLog>> GetApiCallLogsAsync() =>
        Task.FromResult<IReadOnlyList<MesApiCallLog>>(Array.Empty<MesApiCallLog>());

    public Task<Result> RetryUploadAsync(string taskId) =>
        Task.FromResult(Result.Success());

    public Task<Result> RetryFailedUploadsAsync() =>
        Task.FromResult(Result.Success());
}
