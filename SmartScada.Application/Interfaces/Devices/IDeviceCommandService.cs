using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;

namespace SmartScada.Application.Interfaces.Devices;

public interface IDeviceCommandService
{
    Task<Result> SendCommandAsync(DeviceId deviceId, DeviceCommand command);
    Task<Result> ConnectAsync(DeviceId deviceId);
    Task<Result> DisconnectAsync(DeviceId deviceId);
}
