using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public sealed class PlcDriverManager : IPlcDriverManager
{
    private readonly Dictionary<string, Device> devicesById;
    private readonly Dictionary<string, IPlcDriver> driversByDeviceId;
    private readonly PlcTagCatalog tagCatalog;

    public PlcDriverManager(
        PlcOptions options,
        PlcTagCatalog tagCatalog,
        IReadOnlyList<IPlcDriverFactory> driverFactories)
    {
        this.tagCatalog = tagCatalog;

        devicesById = options.Devices
            .Where(x => x.Enabled && !string.IsNullOrWhiteSpace(x.DeviceId))
            .Select(CreateDevice)
            .ToDictionary(x => x.Id.Value, x => x, StringComparer.OrdinalIgnoreCase);

        driversByDeviceId = new Dictionary<string, IPlcDriver>(StringComparer.OrdinalIgnoreCase);

        foreach (var deviceOptions in options.Devices.Where(x => x.Enabled))
        {
            var factory = driverFactories.FirstOrDefault(x => x.CanCreate(deviceOptions.Protocol));
            if (factory is null)
                continue;

            var definitions = tagCatalog.GetByDevice(new DeviceId(deviceOptions.DeviceId));
            driversByDeviceId[deviceOptions.DeviceId] = factory.Create(deviceOptions, definitions);
        }
    }

    public Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Device>>(devicesById.Values.ToArray());

    public Task<Device?> GetDeviceAsync(DeviceId deviceId, CancellationToken cancellationToken = default)
    {
        devicesById.TryGetValue(deviceId.Value, out var device);
        return Task.FromResult(device);
    }

    public Task<Result<IPlcDriver>> GetDriverAsync(DeviceId deviceId, CancellationToken cancellationToken = default)
    {
        if (driversByDeviceId.TryGetValue(deviceId.Value, out var driver))
            return Task.FromResult(Result<IPlcDriver>.Success(driver));

        return Task.FromResult(Result<IPlcDriver>.Failure($"PLC driver for device '{deviceId}' is not registered."));
    }

    public async Task<Result> ConnectAsync(DeviceId deviceId, CancellationToken cancellationToken = default)
    {
        var driverResult = await GetDriverAsync(deviceId, cancellationToken);
        if (driverResult.IsFailure || driverResult.Value is null)
            return Result.Failure(driverResult.Error ?? "PLC driver not found.");

        if (devicesById.TryGetValue(deviceId.Value, out var device))
            device.UpdateConnectionStatus(DeviceConnectionStatus.Connecting);

        var result = await driverResult.Value.ConnectAsync(cancellationToken);
        UpdateDeviceConnection(deviceId, result.IsSuccess);
        return result;
    }

    public async Task<Result> DisconnectAsync(DeviceId deviceId, CancellationToken cancellationToken = default)
    {
        var driverResult = await GetDriverAsync(deviceId, cancellationToken);
        if (driverResult.IsFailure || driverResult.Value is null)
            return Result.Failure(driverResult.Error ?? "PLC driver not found.");

        var result = await driverResult.Value.DisconnectAsync(cancellationToken);

        if (devicesById.TryGetValue(deviceId.Value, out var device))
        {
            device.UpdateConnectionStatus(DeviceConnectionStatus.Disconnected);
            device.UpdateStatus(DeviceStatus.Offline);
        }

        return result;
    }

    public async Task<PlcReadResult> ReadAsync(
        PlcScanTagDefinition tagDefinition,
        CancellationToken cancellationToken = default)
    {
        var driverResult = await GetDriverAsync(tagDefinition.DeviceId, cancellationToken);
        if (driverResult.IsFailure || driverResult.Value is null)
            return PlcReadResult.Failure(tagDefinition.Address, driverResult.Error ?? "PLC driver not found.");

        var result = await driverResult.Value.ReadAsync(tagDefinition.Address, cancellationToken);
        if (result.IsFailure)
            UpdateDeviceConnection(tagDefinition.DeviceId, connected: false);

        return result;
    }

    public async Task<PlcWriteResult> WriteAsync(
        PlcScanTagDefinition tagDefinition,
        object? value,
        CancellationToken cancellationToken = default)
    {
        if (!tagDefinition.IsWritable)
            return PlcWriteResult.Failure(tagDefinition.Address, value, $"PLC tag '{tagDefinition.TagName}' is read-only.");

        var driverResult = await GetDriverAsync(tagDefinition.DeviceId, cancellationToken);
        if (driverResult.IsFailure || driverResult.Value is null)
            return PlcWriteResult.Failure(tagDefinition.Address, value, driverResult.Error ?? "PLC driver not found.");

        var result = await driverResult.Value.WriteAsync(tagDefinition.Address, value, cancellationToken);
        if (result.IsFailure)
            UpdateDeviceConnection(tagDefinition.DeviceId, connected: false);

        return result;
    }

    private void UpdateDeviceConnection(DeviceId deviceId, bool connected)
    {
        if (!devicesById.TryGetValue(deviceId.Value, out var device))
            return;

        device.UpdateConnectionStatus(connected ? DeviceConnectionStatus.Connected : DeviceConnectionStatus.Error);
        device.UpdateStatus(connected ? DeviceStatus.Online : DeviceStatus.Offline);
    }

    private static Device CreateDevice(PlcDeviceOptions options)
    {
        var device = new Device(
            new DeviceId(options.DeviceId),
            string.IsNullOrWhiteSpace(options.Name) ? options.DeviceId : options.Name,
            DeviceType.PLC,
            options.Host,
            options.Port);

        device.UpdateStatus(DeviceStatus.Offline);
        device.UpdateConnectionStatus(DeviceConnectionStatus.Disconnected);
        return device;
    }
}
