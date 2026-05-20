using System.Diagnostics;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.Runtime;
using SmartScada.Domain.Devices;

namespace SmartScada.Communication.Diagnostics;

public sealed class CommunicationDeviceTestService : ICommunicationDeviceTestService
{
    private readonly PlcOptions plcOptions;
    private readonly CommunicationOptions communicationOptions;
    private readonly PlcTagCatalog tagCatalog;
    private readonly IReadOnlyList<IPlcDriverFactory> driverFactories;

    public CommunicationDeviceTestService(
        PlcOptions plcOptions,
        CommunicationOptions communicationOptions,
        PlcTagCatalog tagCatalog,
        IEnumerable<IPlcDriverFactory> driverFactories)
    {
        this.plcOptions = plcOptions;
        this.communicationOptions = communicationOptions;
        this.tagCatalog = tagCatalog;
        this.driverFactories = driverFactories.ToArray();
    }

    public async Task<CommunicationDeviceTestResult> TestDeviceConnectionAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        var testedAt = DateTime.UtcNow;
        var options = FindDeviceOptions(deviceId);

        if (options is null)
        {
            return new CommunicationDeviceTestResult(
                deviceId,
                deviceId,
                "Unknown",
                null,
                null,
                false,
                0,
                $"未找到 PLC 设备配置：{deviceId}",
                $"未找到 PLC 设备配置：{deviceId}",
                testedAt);
        }

        if (!options.Enabled)
        {
            return CreateResult(options, false, 0, "当前设备未启用，已跳过真实连接测试。", testedAt);
        }

        var factory = driverFactories.FirstOrDefault(x => x.CanCreate(options.Protocol));
        if (factory is null)
        {
            return CreateResult(options, false, 0, $"当前协议没有可用 Driver：{options.Protocol}", testedAt);
        }

        var definitions = tagCatalog.GetByDevice(new DeviceId(options.DeviceId));
        var driver = factory.Create(options, definitions);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = await driver.ConnectAsync(cancellationToken);
            stopwatch.Stop();

            if (result.IsFailure)
                return CreateResult(options, false, stopwatch.ElapsedMilliseconds, result.Error ?? "真实设备连接失败。", testedAt);

            return CreateResult(options, true, stopwatch.ElapsedMilliseconds, "真实设备连接测试成功。", testedAt);
        }
        finally
        {
            await driver.DisconnectAsync(CancellationToken.None);

            if (driver is IDisposable disposable)
                disposable.Dispose();
        }
    }

    private PlcDeviceOptions? FindDeviceOptions(string deviceId)
    {
        var communicationDevice = communicationOptions.Devices.FirstOrDefault(x =>
            string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));

        if (communicationDevice is not null)
        {
            return new PlcDeviceOptions
            {
                DeviceId = communicationDevice.DeviceId,
                Name = communicationDevice.Name,
                Protocol = communicationDevice.Protocol.ToString(),
                Host = communicationDevice.Host ?? "127.0.0.1",
                Port = communicationDevice.Port ?? 0,
                TimeoutMs = communicationDevice.TimeoutMs,
                SlaveId = ReadIntParameter(communicationDevice.Parameters, "SlaveId", 1),
                Enabled = communicationDevice.Enabled
            };
        }

        return plcOptions.Devices.FirstOrDefault(x =>
            string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
    }

    private static int ReadIntParameter(
        IReadOnlyDictionary<string, string> parameters,
        string key,
        int defaultValue)
    {
        return parameters.TryGetValue(key, out var value) && int.TryParse(value, out var parsed)
            ? parsed
            : defaultValue;
    }

    private static CommunicationDeviceTestResult CreateResult(
        PlcDeviceOptions options,
        bool isSuccess,
        long elapsedMs,
        string message,
        DateTime testedAt)
    {
        return new CommunicationDeviceTestResult(
            options.DeviceId,
            string.IsNullOrWhiteSpace(options.Name) ? options.DeviceId : options.Name,
            options.Protocol,
            options.Host,
            options.Port,
            isSuccess,
            elapsedMs,
            message,
            isSuccess ? null : message,
            testedAt);
    }
}
