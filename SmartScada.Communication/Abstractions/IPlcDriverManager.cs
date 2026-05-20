using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPlcDriverManager
{
    Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken = default);
    Task<Device?> GetDeviceAsync(DeviceId deviceId, CancellationToken cancellationToken = default);
    Task<Result<IPlcDriver>> GetDriverAsync(DeviceId deviceId, CancellationToken cancellationToken = default);
    Task<Result> ConnectAsync(DeviceId deviceId, CancellationToken cancellationToken = default);
    Task<Result> DisconnectAsync(DeviceId deviceId, CancellationToken cancellationToken = default);
    Task<PlcReadResult> ReadAsync(PlcScanTagDefinition tagDefinition, CancellationToken cancellationToken = default);
    Task<PlcWriteResult> WriteAsync(
        PlcScanTagDefinition tagDefinition,
        object? value,
        CancellationToken cancellationToken = default);
}
