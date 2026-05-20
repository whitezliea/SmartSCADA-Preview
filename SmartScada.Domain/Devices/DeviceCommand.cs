namespace SmartScada.Domain.Devices;

public sealed class DeviceCommand
{
    public string CommandName { get; }
    public string? Parameter { get; }
    public DateTime IssuedAt { get; }

    public DeviceCommand(string commandName, string? parameter = null)
    {
        CommandName = commandName;
        Parameter = parameter;
        IssuedAt = DateTime.UtcNow;
    }
}
