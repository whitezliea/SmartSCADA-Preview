namespace SmartScada.Communication.Configuration;

public sealed class PlcDeviceOptions
{
    public string DeviceId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Protocol { get; init; } = "ModbusTcp";
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 502;
    public int TimeoutMs { get; init; } = 1000;
    public int SlaveId { get; init; } = 1;
    public bool Enabled { get; init; } = true;
}
