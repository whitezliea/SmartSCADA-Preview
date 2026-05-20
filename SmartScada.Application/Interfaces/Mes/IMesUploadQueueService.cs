namespace SmartScada.Application.Interfaces.Mes;

public interface IMesUploadQueueService
{
    Task EnqueueAsync(
        MesUploadRequest request,
        CancellationToken cancellationToken = default);

    Task RetryTaskAsync(
        string taskId,
        CancellationToken cancellationToken = default);

    Task RetryPendingAsync(CancellationToken cancellationToken = default);
}
