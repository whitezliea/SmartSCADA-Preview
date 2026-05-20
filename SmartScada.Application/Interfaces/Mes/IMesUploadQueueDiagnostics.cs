namespace SmartScada.Application.Interfaces.Mes;

public interface IMesUploadQueueDiagnostics
{
    Task<MesUploadQueueSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}

public sealed class MesUploadQueueSnapshot
{
    public int PendingCount { get; init; }
    public int UploadingCount { get; init; }
    public int FailedCount { get; init; }
    public int SucceededCount { get; init; }
    public int DeadLetterCount { get; init; }
    public int RetryCount { get; init; }
    public string LastError { get; init; } = string.Empty;
}
