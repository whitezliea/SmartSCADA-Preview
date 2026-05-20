using SmartScada.Application.Interfaces.Runtime;

namespace SmartScada.App.Bootstrapper;

public sealed class StartupRuntimeSelection
{
    public string Mode { get; init; } = RuntimeModes.Simulation;
    public string DisplayName { get; init; } = "模拟器演示配置";
    public string BaseConfigurationPath { get; init; } = "appsettings.json";
    public string CommunicationDevicesPath { get; init; } = "config/communication/devices.json";
    public string CommunicationTagsPath { get; init; } = "config/communication/tags.json";
    public DateTimeOffset? SelectedAt { get; init; }

    public bool IsSimulation =>
        string.Equals(Mode, RuntimeModes.Simulation, StringComparison.OrdinalIgnoreCase);

    public bool IsRealPlc =>
        string.Equals(Mode, RuntimeModes.RealPlc, StringComparison.OrdinalIgnoreCase);

    public RuntimeOptions ToRuntimeOptions() => new()
    {
        Mode = IsRealPlc ? RuntimeModes.RealPlc : RuntimeModes.Simulation
    };
}
