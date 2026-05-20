using SmartScada.Domain.Common;

namespace SmartScada.Domain.Devices;

public sealed class Device : Entity<DeviceId>
{
    public string Name { get; private set; }
    public DeviceType Type { get; private set; }
    public DeviceStatus Status { get; private set; }
    public DeviceConnectionStatus ConnectionStatus { get; private set; }
    public string IpAddress { get; private set; }
    public int Port { get; private set; }
    public DateTime LastHeartbeat { get; private set; }

    public Device(
        DeviceId id,
        string name,
        DeviceType type,
        string ipAddress,
        int port)
        : base(id)
    {
        Name = name;
        Type = type;
        IpAddress = ipAddress;
        Port = port;
        Status = DeviceStatus.Offline;
        ConnectionStatus = DeviceConnectionStatus.Disconnected;
    }

    public void UpdateConnectionStatus(DeviceConnectionStatus status)
    {
        ConnectionStatus = status;

        if (status == DeviceConnectionStatus.Connected)
            LastHeartbeat = DateTime.UtcNow;
    }

    public void UpdateStatus(DeviceStatus status)
    {
        Status = status;
    }
}
