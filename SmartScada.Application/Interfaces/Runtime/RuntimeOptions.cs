namespace SmartScada.Application.Interfaces.Runtime;

public sealed class RuntimeOptions
{
    public const string SectionName = "Runtime";

    public string Mode { get; init; } = RuntimeModes.Simulation;

    public bool IsSimulation =>
        string.Equals(Mode, RuntimeModes.Simulation, StringComparison.OrdinalIgnoreCase);

    public bool IsRealPlc =>
        string.Equals(Mode, RuntimeModes.RealPlc, StringComparison.OrdinalIgnoreCase);
}

public static class RuntimeModes
{
    public const string Simulation = "Simulation";
    public const string RealPlc = "RealPlc";
}
