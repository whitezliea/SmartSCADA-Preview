using SmartScada.Communication.Configuration;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPlcDriverFactory
{
    bool CanCreate(string protocol);
    IPlcDriver Create(PlcDeviceOptions options, IReadOnlyList<PlcScanTagDefinition> tagDefinitions);
}
