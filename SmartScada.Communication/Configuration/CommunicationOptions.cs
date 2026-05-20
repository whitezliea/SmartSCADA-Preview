namespace SmartScada.Communication.Configuration;

public sealed class CommunicationOptions
{
    public const string SectionName = "Communication";

    public List<CommunicationDeviceOptions> Devices { get; init; } = new();
    public List<CommunicationTagOptions> Tags { get; init; } = new();
}
