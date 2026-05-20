using SmartScada.Domain.Common;
using SmartScada.Domain.Mes;

namespace SmartScada.Application.Interfaces.Mes;

public interface IMesApplicationService
{
    Task<Result> TestConnectionAsync();
    Task<WorkOrder?> FetchCurrentWorkOrderAsync();
    Task<Result> UploadProductionResultAsync(ProductionResult result);
    Task<Result> UploadVisionResultAsync(string workOrderNo, string resultId);
    Task<Result> UploadAlarmEventAsync(string alarmId);
    Task<IReadOnlyList<MesUploadTask>> GetUploadTasksAsync();
    Task<IReadOnlyList<MesApiCallLog>> GetApiCallLogsAsync();
    Task<Result> RetryUploadAsync(string taskId);
    Task<Result> RetryFailedUploadsAsync();
}
