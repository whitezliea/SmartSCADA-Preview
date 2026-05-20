namespace SmartScada.Application.Interfaces.Simulator;

public sealed class SimulatorOptions
{
    public string LoadProfileName { get; init; } = "Demo";
    public int TickIntervalMs { get; init; } = 1000;
    public int ProductionIntervalMs { get; init; } = 3000;
    public int VisionIntervalMs { get; init; } = 3000;
    public int CycleJitterMs { get; init; } = 300;
    public int TagCount { get; init; } = 50;
    public double AnalogChangeRate { get; init; } = 0.2;
    public double AnalogDeadband { get; init; } = 0.01;
    public double CommunicationFaultRate { get; init; }
    public double OkRate { get; init; } = 0.85;
    public bool AutoGenerateVisionResult { get; init; } = true;
    public bool DeadbandEnabled { get; init; } = true;
    public bool AlarmBurstEnabled { get; init; }
    public bool StopWhenWorkOrderCompleted { get; init; }
    public int? RandomSeed { get; init; }
}
