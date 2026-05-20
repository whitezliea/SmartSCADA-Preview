using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPlcDriver
{
    DeviceId DeviceId { get; }
    string Protocol { get; }
    bool IsConnected { get; }

    Task<Result> ConnectAsync(CancellationToken cancellationToken = default);
    Task<Result> DisconnectAsync(CancellationToken cancellationToken = default);
    Task<PlcReadResult> ReadAsync(PlcAddress address, CancellationToken cancellationToken = default);
    Task<PlcWriteResult> WriteAsync(PlcAddress address, object? value, CancellationToken cancellationToken = default);
}
