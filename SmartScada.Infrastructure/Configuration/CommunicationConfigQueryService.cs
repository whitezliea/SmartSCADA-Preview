using System.Text.Json;
using SmartScada.Application.Interfaces.Communication;

namespace SmartScada.Infrastructure.Configuration;

public sealed class CommunicationConfigQueryService : ICommunicationConfigQueryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly CommunicationConfigFileStore fileStore;

    public CommunicationConfigQueryService(CommunicationConfigFileStore fileStore)
    {
        this.fileStore = fileStore;
    }

    public Task<IReadOnlyList<CommunicationDeviceConfigDto>> GetDevicesAsync(
        CancellationToken cancellationToken = default)
    {
        var devices = ReadDevicesFile();
        return Task.FromResult<IReadOnlyList<CommunicationDeviceConfigDto>>(devices);
    }

    public Task<IReadOnlyList<CommunicationTagConfigDto>> GetTagsAsync(
        string? deviceId = null,
        CancellationToken cancellationToken = default)
    {
        var tags = ReadTagsFile();

        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            tags = tags
                .Where(x => string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return Task.FromResult<IReadOnlyList<CommunicationTagConfigDto>>(tags);
    }

    private List<CommunicationDeviceConfigDto> ReadDevicesFile()
    {
        if (!File.Exists(fileStore.DevicesPath))
            return new List<CommunicationDeviceConfigDto>();

        using var stream = File.OpenRead(fileStore.DevicesPath);
        var document = JsonSerializer.Deserialize<CommunicationDevicesDocument>(stream, JsonOptions);
        return document?.Devices
            .Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
            .ToList() ?? new List<CommunicationDeviceConfigDto>();
    }

    private List<CommunicationTagConfigDto> ReadTagsFile()
    {
        if (!File.Exists(fileStore.TagsPath))
            return new List<CommunicationTagConfigDto>();

        using var stream = File.OpenRead(fileStore.TagsPath);
        var document = JsonSerializer.Deserialize<CommunicationTagsDocument>(stream, JsonOptions);
        return document?.Tags
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .ToList() ?? new List<CommunicationTagConfigDto>();
    }
}
