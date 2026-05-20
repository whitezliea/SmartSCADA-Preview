using SmartScada.Domain.Tags;

namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationHealthService
{
    Task<IReadOnlyList<CommunicationHealthSnapshot>> GetAllHealthAsync(
        CancellationToken cancellationToken = default);

    Task<CommunicationHealthSnapshot?> GetHealthAsync(
        string deviceId,
        CancellationToken cancellationToken = default);
}

public sealed class CommunicationHealthSnapshot
{
    public string DeviceId { get; init; } = string.Empty;
    public bool IsConnected { get; init; }
    public TagQuality Quality { get; init; } = TagQuality.Stale;
    public double FailureRate { get; init; }
    public long ScanCount { get; init; }
    public long SuccessCount { get; init; }
    public long FailureCount { get; init; }
    public TimeSpan LastScanElapsed { get; init; }
    public string? LastError { get; init; }
    public DateTime? LastSuccessAt { get; init; }
    public DateTime? LastFailureAt { get; init; }
    public DateTime LastUpdatedAt { get; init; } = DateTime.UtcNow;
}
