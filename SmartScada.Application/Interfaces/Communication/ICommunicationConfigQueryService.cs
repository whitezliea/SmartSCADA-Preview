namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationConfigQueryService
{
    Task<IReadOnlyList<CommunicationDeviceConfigDto>> GetDevicesAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CommunicationTagConfigDto>> GetTagsAsync(
        string? deviceId = null,
        CancellationToken cancellationToken = default);
}

