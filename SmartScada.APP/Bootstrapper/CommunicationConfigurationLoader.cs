using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Configuration;

namespace SmartScada.App.Bootstrapper;

internal sealed class CommunicationConfigurationLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IConfiguration configuration;

    public CommunicationConfigurationLoader(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    public CommunicationConfigurationLoadResult Load()
    {
        var devicesPath = ResolvePath(
            configuration["ConfigFiles:CommunicationDevices"],
            "config/communication/devices.json");
        var tagsPath = ResolvePath(
            configuration["ConfigFiles:CommunicationTags"],
            "config/communication/tags.json");

        if (!File.Exists(devicesPath))
            throw new FileNotFoundException("真实通信设备配置文件不存在。", devicesPath);

        if (!File.Exists(tagsPath))
            throw new FileNotFoundException("真实通信 Tag 配置文件不存在。", tagsPath);

        var devices = ReadDocument<CommunicationDevicesDocument>(devicesPath).Devices
            .Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
            .ToList();
        var tags = ReadDocument<CommunicationTagsDocument>(tagsPath).Tags
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .ToList();

        ValidateReferences(devices, tags, devicesPath, tagsPath);

        var options = new CommunicationOptions
        {
            Devices = devices.Select(ToDeviceOptions).ToList(),
            Tags = tags.Select(ToTagOptions).ToList()
        };

        return new CommunicationConfigurationLoadResult(options, devicesPath, tagsPath);
    }

    private static void ValidateReferences(
        IReadOnlyList<CommunicationDeviceConfigDto> devices,
        IReadOnlyList<CommunicationTagConfigDto> tags,
        string devicesPath,
        string tagsPath)
    {
        if (devices.Count == 0)
            throw new InvalidOperationException($"真实通信设备配置为空：{devicesPath}");

        if (tags.Count == 0)
            throw new InvalidOperationException($"真实通信 Tag 配置为空：{tagsPath}");

        var deviceIds = devices
            .Select(x => x.DeviceId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var invalidTag = tags.FirstOrDefault(x => string.IsNullOrWhiteSpace(x.DeviceId) || !deviceIds.Contains(x.DeviceId));
        if (invalidTag is not null)
            throw new InvalidOperationException($"Tag {invalidTag.Name} 引用了不存在的 DeviceId：{invalidTag.DeviceId}");
    }

    private static CommunicationDeviceOptions ToDeviceOptions(CommunicationDeviceConfigDto dto)
    {
        return new CommunicationDeviceOptions
        {
            DeviceId = dto.DeviceId,
            Name = dto.Name,
            Protocol = ParseProtocol(dto.Protocol),
            Enabled = dto.Enabled,
            Host = dto.Host,
            Port = dto.Port,
            TimeoutMs = dto.TimeoutMs,
            RetryCount = dto.RetryCount,
            AutoReconnect = dto.AutoReconnect,
            Parameters = new Dictionary<string, string>(dto.Parameters, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static CommunicationTagOptions ToTagOptions(CommunicationTagConfigDto dto)
    {
        return new CommunicationTagOptions
        {
            Name = dto.Name,
            DeviceId = dto.DeviceId,
            Address = dto.Address,
            Topic = dto.Topic,
            PayloadPath = dto.PayloadPath,
            DataType = dto.DataType,
            ScanRateMs = dto.ScanRateMs,
            IsWritable = dto.IsWritable
        };
    }

    private static ProtocolKind ParseProtocol(string protocol)
    {
        if (Enum.TryParse<ProtocolKind>(protocol, ignoreCase: true, out var parsed))
            return parsed;

        if (protocol.Contains("Modbus", StringComparison.OrdinalIgnoreCase))
            return ProtocolKind.ModbusTcp;

        if (protocol.Contains("S7", StringComparison.OrdinalIgnoreCase) ||
            protocol.Contains("Siemens", StringComparison.OrdinalIgnoreCase))
            return ProtocolKind.SiemensS7;

        if (protocol.Contains("Mqtt", StringComparison.OrdinalIgnoreCase))
            return ProtocolKind.Mqtt;

        if (protocol.Contains("Opc", StringComparison.OrdinalIgnoreCase))
            return ProtocolKind.OpcUa;

        if (protocol.Contains("Serial", StringComparison.OrdinalIgnoreCase))
            return ProtocolKind.Serial;

        return ProtocolKind.Unknown;
    }

    private static T ReadDocument<T>(string path) where T : new()
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, JsonOptions) ?? new T();
    }

    private static string ResolvePath(string? configuredPath, string fallbackRelativePath)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? fallbackRelativePath
            : configuredPath;

        return Path.IsPathRooted(path)
            ? path
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }

    private sealed class CommunicationDevicesDocument
    {
        public List<CommunicationDeviceConfigDto> Devices { get; init; } = new();
    }

    private sealed class CommunicationTagsDocument
    {
        public List<CommunicationTagConfigDto> Tags { get; init; } = new();
    }
}

internal sealed record CommunicationConfigurationLoadResult(
    CommunicationOptions Options,
    string DevicesPath,
    string TagsPath);
