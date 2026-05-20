using System.Text.Json;
using SmartScada.Application.Interfaces.Communication;

namespace SmartScada.Infrastructure.Configuration;

public sealed class CommunicationConfigManagementService : ICommunicationConfigManagementService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly CommunicationConfigFileStore fileStore;

    public CommunicationConfigManagementService(CommunicationConfigFileStore fileStore)
    {
        this.fileStore = fileStore;
    }

    public Task<CommunicationConfigValidationResult> ValidateAsync(
        CommunicationConfigSnapshotDto snapshot,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Validate(snapshot));
    }

    public async Task<CommunicationConfigOperationResult> ApplyAsync(
        CommunicationConfigSnapshotDto snapshot,
        CancellationToken cancellationToken = default)
    {
        var validation = Validate(snapshot);
        if (!validation.IsValid)
        {
            return new CommunicationConfigOperationResult(
                false,
                "通信配置校验失败，未应用。",
                fileStore.DevicesPath,
                fileStore.TagsPath,
                validation);
        }

        var devicesTempPath = $"{fileStore.DevicesPath}.tmp";
        var tagsTempPath = $"{fileStore.TagsPath}.tmp";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fileStore.DevicesPath)!);
            Directory.CreateDirectory(Path.GetDirectoryName(fileStore.TagsPath)!);

            await WriteJsonAsync(
                devicesTempPath,
                new CommunicationDevicesDocument
                {
                    Devices = snapshot.Devices.ToList()
                },
                cancellationToken);

            await WriteJsonAsync(
                tagsTempPath,
                new CommunicationTagsDocument
                {
                    Tags = snapshot.Tags.ToList()
                },
                cancellationToken);

            File.Move(devicesTempPath, fileStore.DevicesPath, overwrite: true);
            File.Move(tagsTempPath, fileStore.TagsPath, overwrite: true);

            return new CommunicationConfigOperationResult(
                true,
                "通信配置已应用到最新 devices.json / tags.json。当前真实通信运行时如已启动采集，建议重启应用或后续接入热加载。",
                fileStore.DevicesPath,
                fileStore.TagsPath,
                validation);
        }
        catch (Exception ex)
        {
            DeleteIfExists(devicesTempPath);
            DeleteIfExists(tagsTempPath);

            return new CommunicationConfigOperationResult(
                false,
                $"通信配置应用失败，最新配置未完成覆盖：{ex.Message}",
                fileStore.DevicesPath,
                fileStore.TagsPath,
                validation);
        }
    }

    private CommunicationConfigValidationResult Validate(CommunicationConfigSnapshotDto snapshot)
    {
        var issues = new List<CommunicationConfigValidationIssue>();
        var deviceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (snapshot.Devices.Count == 0)
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Empty",
                "至少需要保留一个通信设备配置。",
                "Error",
                null));
        }

        foreach (var device in snapshot.Devices)
        {
            if (string.IsNullOrWhiteSpace(device.DeviceId))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Device.DeviceId.Empty",
                    "设备 DeviceId 不能为空。",
                    "Error",
                    device.Name));
                continue;
            }

            if (!deviceIds.Add(device.DeviceId))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Device.DeviceId.Duplicate",
                    $"设备 DeviceId 重复：{device.DeviceId}。",
                    "Error",
                    device.DeviceId));
            }

            if (string.IsNullOrWhiteSpace(device.Protocol))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Device.Protocol.Empty",
                    $"设备 {device.DeviceId} 的协议不能为空。",
                    "Error",
                    device.DeviceId));
            }

            if (device.Enabled)
                ValidateEnabledDevice(device, issues);
        }

        foreach (var tag in snapshot.Tags)
        {
            if (string.IsNullOrWhiteSpace(tag.Name))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Tag.Name.Empty",
                    "Tag 名称不能为空。",
                    "Error",
                    tag.DeviceId));
            }

            if (string.IsNullOrWhiteSpace(tag.DeviceId) || !deviceIds.Contains(tag.DeviceId))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Tag.DeviceId.Invalid",
                    $"Tag {tag.Name} 引用了不存在的 DeviceId：{tag.DeviceId}。",
                    "Error",
                    tag.Name));
            }

            if (tag.ScanRateMs < 0)
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Tag.ScanRate.Invalid",
                    $"Tag {tag.Name} 的扫描周期不能小于 0。",
                    "Error",
                    tag.Name));
            }

            if (string.IsNullOrWhiteSpace(tag.Address) &&
                string.IsNullOrWhiteSpace(tag.Topic))
            {
                issues.Add(new CommunicationConfigValidationIssue(
                    "Tag.AddressOrTopic.Empty",
                    $"Tag {tag.Name} 必须配置 Address 或 Topic。",
                    "Error",
                    tag.Name));
            }
        }

        return new CommunicationConfigValidationResult(
            issues.All(x => !string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)),
            issues);
    }

    private static void ValidateEnabledDevice(
        CommunicationDeviceConfigDto device,
        List<CommunicationConfigValidationIssue> issues)
    {
        var protocol = device.Protocol.Trim();
        var requiresTcpEndpoint =
            protocol.Contains("Modbus", StringComparison.OrdinalIgnoreCase) ||
            protocol.Contains("S7", StringComparison.OrdinalIgnoreCase) ||
            protocol.Contains("Siemens", StringComparison.OrdinalIgnoreCase) ||
            protocol.Contains("Opc", StringComparison.OrdinalIgnoreCase) ||
            protocol.Contains("Mqtt", StringComparison.OrdinalIgnoreCase);

        if (requiresTcpEndpoint && string.IsNullOrWhiteSpace(device.Host))
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Host.Empty",
                $"已启用设备 {device.DeviceId} 必须配置 Host。",
                "Error",
                device.DeviceId));
        }

        if (requiresTcpEndpoint && (!device.Port.HasValue || device.Port <= 0 || device.Port > 65535))
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Port.Invalid",
                $"已启用设备 {device.DeviceId} 必须配置 1-65535 范围内的 Port。",
                "Error",
                device.DeviceId));
        }

        if (device.TimeoutMs <= 0)
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Timeout.Invalid",
                $"已启用设备 {device.DeviceId} 的 TimeoutMs 必须大于 0。",
                "Error",
                device.DeviceId));
        }

        if (device.RetryCount < 0)
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Retry.Invalid",
                $"已启用设备 {device.DeviceId} 的 RetryCount 不能小于 0。",
                "Error",
                device.DeviceId));
        }

        if (protocol.Contains("Modbus", StringComparison.OrdinalIgnoreCase) &&
            !HasParameter(device, "SlaveId") &&
            !HasParameter(device, "UnitId"))
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.Modbus.SlaveId.Missing",
                $"Modbus 设备 {device.DeviceId} 建议配置 SlaveId 或 UnitId。",
                "Error",
                device.DeviceId));
        }

        if ((protocol.Contains("S7", StringComparison.OrdinalIgnoreCase) ||
             protocol.Contains("Siemens", StringComparison.OrdinalIgnoreCase)) &&
            (!HasParameter(device, "Rack") || !HasParameter(device, "Slot")))
        {
            issues.Add(new CommunicationConfigValidationIssue(
                "Device.S7.RackSlot.Missing",
                $"S7 设备 {device.DeviceId} 必须配置 Rack 和 Slot。",
                "Error",
                device.DeviceId));
        }
    }

    private static bool HasParameter(CommunicationDeviceConfigDto device, string key) =>
        device.Parameters.TryGetValue(key, out var value) &&
        !string.IsNullOrWhiteSpace(value);

    private static async Task WriteJsonAsync<T>(
        string path,
        T document,
        CancellationToken cancellationToken)
    {
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, document, JsonOptions, cancellationToken);
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
