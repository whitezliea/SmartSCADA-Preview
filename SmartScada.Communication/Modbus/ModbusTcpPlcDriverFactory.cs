using SmartScada.Communication.Configuration;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Modbus;

public sealed class ModbusTcpPlcDriverFactory : IPlcDriverFactory
{
    public bool CanCreate(string protocol) =>
        string.Equals(protocol, "ModbusTcp", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(protocol, "Modbus", StringComparison.OrdinalIgnoreCase);

    public IPlcDriver Create(PlcDeviceOptions options, IReadOnlyList<PlcScanTagDefinition> tagDefinitions) =>
        new ModbusTcpPlcDriver(options);
}
