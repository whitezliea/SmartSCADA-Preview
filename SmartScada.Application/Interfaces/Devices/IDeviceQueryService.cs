using SmartScada.Domain.Devices;

namespace SmartScada.Application.Interfaces.Devices;

public interface IDeviceQueryService
{
    Task<IReadOnlyList<Device>> GetAllDevicesAsync();
    Task<Device?> GetDeviceAsync(DeviceId deviceId);
    Task<DeviceStatus> GetDeviceStatusAsync(DeviceId deviceId);
}
