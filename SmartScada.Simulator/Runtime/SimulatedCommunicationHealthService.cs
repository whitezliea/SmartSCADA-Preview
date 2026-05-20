using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatedCommunicationHealthService : ICommunicationHealthService
{
    private readonly IDeviceQueryService deviceQueryService;
    private readonly ITagQueryService tagQueryService;

    public SimulatedCommunicationHealthService(
        IDeviceQueryService deviceQueryService,
        ITagQueryService tagQueryService)
    {
        this.deviceQueryService = deviceQueryService;
        this.tagQueryService = tagQueryService;
    }

    public async Task<IReadOnlyList<CommunicationHealthSnapshot>> GetAllHealthAsync(
        CancellationToken cancellationToken = default)
    {
        var devices = await deviceQueryService.GetAllDevicesAsync();
        var tags = await tagQueryService.GetAllTagsAsync();
        var now = DateTime.UtcNow;

        return devices
            .Where(x => x.Type == DeviceType.PLC)
            .Select(device => CreateSnapshot(device, tags, now))
            .ToArray();
    }

    public async Task<CommunicationHealthSnapshot?> GetHealthAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        var device = await deviceQueryService.GetDeviceAsync(new DeviceId(deviceId));
        if (device is null)
            return null;

        var tags = await tagQueryService.GetAllTagsAsync();
        return CreateSnapshot(device, tags, DateTime.UtcNow);
    }

    private static CommunicationHealthSnapshot CreateSnapshot(
        Device device,
        IReadOnlyList<Tag> tags,
        DateTime now)
    {
        var deviceTags = tags
            .Where(x => x.Source == TagSource.PLC &&
                        x.Name.StartsWith(device.Name, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var badTagCount = deviceTags.Count(x => x.Quality is TagQuality.Bad or TagQuality.Stale);
        var isConnected = device.ConnectionStatus == DeviceConnectionStatus.Connected ||
                          device.Status != DeviceStatus.Offline;
        var scanCount = Math.Max(deviceTags.Length, 1);

        return new CommunicationHealthSnapshot
        {
            DeviceId = device.Id.Value,
            IsConnected = isConnected,
            Quality = !isConnected
                ? TagQuality.Stale
                : badTagCount == 0
                    ? TagQuality.Good
                    : TagQuality.Uncertain,
            FailureRate = deviceTags.Length == 0 ? 0 : (double)badTagCount / deviceTags.Length,
            ScanCount = scanCount,
            SuccessCount = scanCount - badTagCount,
            FailureCount = badTagCount,
            LastScanElapsed = TimeSpan.Zero,
            LastError = isConnected ? null : "Simulated device is offline.",
            LastSuccessAt = isConnected ? now : null,
            LastFailureAt = isConnected ? null : now,
            LastUpdatedAt = now
        };
    }
}
