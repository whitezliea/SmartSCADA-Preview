namespace SmartScada.Communication.Configuration;

public sealed class PlcOptions
{
    public const string SectionName = "Plc";

    public List<PlcDeviceOptions> Devices { get; init; } = new();
    public List<PlcTagOptions> Tags { get; init; } = new();
}
