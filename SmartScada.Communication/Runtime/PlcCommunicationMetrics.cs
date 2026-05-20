using SmartScada.Domain.Devices;

namespace SmartScada.Communication.Runtime;

public sealed class PlcCommunicationMetrics
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, PlcDeviceCommunicationSnapshot> snapshots = new(StringComparer.OrdinalIgnoreCase);

    public void RecordSuccess(DeviceId deviceId, string groupName, int tagCount, TimeSpan elapsed)
    {
        lock (syncRoot)
        {
            var current = GetOrCreate(deviceId);
            snapshots[deviceId.Value] = current.WithSuccess(groupName, tagCount, elapsed);
        }
    }

    public void RecordFailure(DeviceId deviceId, string groupName, int tagCount, TimeSpan elapsed, string error)
    {
        lock (syncRoot)
        {
            var current = GetOrCreate(deviceId);
            snapshots[deviceId.Value] = current.WithFailure(groupName, tagCount, elapsed, error);
        }
    }

    public IReadOnlyList<PlcDeviceCommunicationSnapshot> GetSnapshots()
    {
        lock (syncRoot)
            return snapshots.Values.OrderBy(x => x.DeviceId.Value).ToArray();
    }

    public PlcDeviceCommunicationSnapshot? GetSnapshot(DeviceId deviceId)
    {
        lock (syncRoot)
            return snapshots.GetValueOrDefault(deviceId.Value);
    }

    private PlcDeviceCommunicationSnapshot GetOrCreate(DeviceId deviceId) =>
        snapshots.GetValueOrDefault(deviceId.Value) ?? PlcDeviceCommunicationSnapshot.Create(deviceId);
}

public sealed class PlcDeviceCommunicationSnapshot
{
    private PlcDeviceCommunicationSnapshot(
        DeviceId deviceId,
        long scanCount,
        long successCount,
        long failureCount,
        long totalTagsRead,
        string? lastGroupName,
        TimeSpan lastScanElapsed,
        DateTime? lastSuccessAt,
        DateTime? lastFailureAt,
        string? lastError)
    {
        DeviceId = deviceId;
        ScanCount = scanCount;
        SuccessCount = successCount;
        FailureCount = failureCount;
        TotalTagsRead = totalTagsRead;
        LastGroupName = lastGroupName;
        LastScanElapsed = lastScanElapsed;
        LastSuccessAt = lastSuccessAt;
        LastFailureAt = lastFailureAt;
        LastError = lastError;
    }

    public DeviceId DeviceId { get; }
    public long ScanCount { get; }
    public long SuccessCount { get; }
    public long FailureCount { get; }
    public long TotalTagsRead { get; }
    public string? LastGroupName { get; }
    public TimeSpan LastScanElapsed { get; }
    public DateTime? LastSuccessAt { get; }
    public DateTime? LastFailureAt { get; }
    public string? LastError { get; }
    public double FailureRate => ScanCount == 0 ? 0 : (double)FailureCount / ScanCount;

    public static PlcDeviceCommunicationSnapshot Create(DeviceId deviceId) =>
        new(deviceId, 0, 0, 0, 0, null, TimeSpan.Zero, null, null, null);

    public PlcDeviceCommunicationSnapshot WithSuccess(string groupName, int tagCount, TimeSpan elapsed) =>
        new(DeviceId, ScanCount + 1, SuccessCount + 1, FailureCount, TotalTagsRead + tagCount, groupName, elapsed, DateTime.UtcNow, LastFailureAt, null);

    public PlcDeviceCommunicationSnapshot WithFailure(string groupName, int tagCount, TimeSpan elapsed, string error) =>
        new(DeviceId, ScanCount + 1, SuccessCount, FailureCount + 1, TotalTagsRead, groupName, elapsed, LastSuccessAt, DateTime.UtcNow, error);
}
