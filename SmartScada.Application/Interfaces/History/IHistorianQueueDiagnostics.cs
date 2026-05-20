namespace SmartScada.Application.Interfaces.History;

public interface IHistorianQueueDiagnostics
{
    Task<HistorianQueueSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}

public sealed class HistorianQueueSnapshot
{
    public int BufferedCount { get; init; }
    public int DroppedCount { get; init; }
    public DateTime? LastFlushAt { get; init; }
}
