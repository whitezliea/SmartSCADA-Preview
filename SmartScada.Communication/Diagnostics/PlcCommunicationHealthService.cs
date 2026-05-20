using SmartScada.Application.Interfaces.Communication;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Runtime;

namespace SmartScada.Communication.Diagnostics;

public sealed class PlcCommunicationHealthService : ICommunicationHealthService
{
    private readonly PlcCommunicationMetrics metrics;

    public PlcCommunicationHealthService(PlcCommunicationMetrics metrics)
    {
        this.metrics = metrics;
    }

    public Task<IReadOnlyList<CommunicationHealthSnapshot>> GetAllHealthAsync(
        CancellationToken cancellationToken = default)
    {
        var snapshots = metrics.GetSnapshots()
            .Select(ToHealthSnapshot)
            .ToArray();

        return Task.FromResult<IReadOnlyList<CommunicationHealthSnapshot>>(snapshots);
    }

    public Task<CommunicationHealthSnapshot?> GetHealthAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        var snapshot = metrics.GetSnapshots()
            .FirstOrDefault(x => string.Equals(x.DeviceId.Value, deviceId, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(snapshot is null ? null : ToHealthSnapshot(snapshot));
    }

    private static CommunicationHealthSnapshot ToHealthSnapshot(PlcDeviceCommunicationSnapshot snapshot)
    {
        var quality = snapshot.LastError is null
            ? TagQuality.Good
            : snapshot.FailureRate >= 0.5
                ? TagQuality.Bad
                : TagQuality.Uncertain;

        return new CommunicationHealthSnapshot
        {
            DeviceId = snapshot.DeviceId.Value,
            IsConnected = snapshot.LastError is null && snapshot.LastSuccessAt.HasValue,
            Quality = quality,
            FailureRate = snapshot.FailureRate,
            ScanCount = snapshot.ScanCount,
            SuccessCount = snapshot.SuccessCount,
            FailureCount = snapshot.FailureCount,
            LastScanElapsed = snapshot.LastScanElapsed,
            LastError = snapshot.LastError,
            LastSuccessAt = snapshot.LastSuccessAt,
            LastFailureAt = snapshot.LastFailureAt,
            LastUpdatedAt = DateTime.UtcNow
        };
    }
}
