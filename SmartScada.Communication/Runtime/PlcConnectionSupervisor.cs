using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Abstractions;

namespace SmartScada.Communication.Runtime;

public sealed class PlcConnectionSupervisor
{
    private readonly IPlcDriverManager driverManager;
    private readonly PlcTagCache tagCache;
    private readonly Dictionary<string, int> failureCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> nextRetryAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly object syncRoot = new();

    public PlcConnectionSupervisor(IPlcDriverManager driverManager, PlcTagCache tagCache)
    {
        this.driverManager = driverManager;
        this.tagCache = tagCache;
    }

    public async Task<Result> EnsureConnectedAsync(DeviceId deviceId, CancellationToken cancellationToken = default)
    {
        if (!CanRetry(deviceId))
            return Result.Failure($"PLC device '{deviceId.Value}' is waiting for retry backoff.");

        var driverResult = await driverManager.GetDriverAsync(deviceId, cancellationToken);
        if (driverResult.IsFailure || driverResult.Value is null)
            return RegisterFailure(deviceId, driverResult.Error ?? "PLC driver not found.");

        if (driverResult.Value.IsConnected)
        {
            RegisterSuccess(deviceId);
            return Result.Success();
        }

        var connectResult = await driverManager.ConnectAsync(deviceId, cancellationToken);
        if (connectResult.IsSuccess)
        {
            RegisterSuccess(deviceId);
            return connectResult;
        }

        return RegisterFailure(deviceId, connectResult.Error ?? "PLC connection failed.");
    }

    private bool CanRetry(DeviceId deviceId)
    {
        lock (syncRoot)
            return !nextRetryAt.TryGetValue(deviceId.Value, out var retryAt) || DateTime.UtcNow >= retryAt;
    }

    private void RegisterSuccess(DeviceId deviceId)
    {
        lock (syncRoot)
        {
            failureCounts.Remove(deviceId.Value);
            nextRetryAt.Remove(deviceId.Value);
        }
    }

    private Result RegisterFailure(DeviceId deviceId, string error)
    {
        lock (syncRoot)
        {
            failureCounts.TryGetValue(deviceId.Value, out var count);
            count++;
            failureCounts[deviceId.Value] = count;

            var backoffSeconds = Math.Min(60, Math.Pow(2, Math.Min(6, count)));
            nextRetryAt[deviceId.Value] = DateTime.UtcNow.AddSeconds(backoffSeconds);
        }

        tagCache.MarkDeviceTags(deviceId, TagQuality.Bad);
        return Result.Failure(error);
    }
}
