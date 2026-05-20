using SmartScada.Application.Interfaces.Communication;

namespace SmartScada.Infrastructure.Configuration;

internal sealed class CommunicationDevicesDocument
{
    public List<CommunicationDeviceConfigDto> Devices { get; init; } = new();
}

internal sealed class CommunicationTagsDocument
{
    public List<CommunicationTagConfigDto> Tags { get; init; } = new();
}
