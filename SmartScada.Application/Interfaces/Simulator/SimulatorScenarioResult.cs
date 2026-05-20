namespace SmartScada.Application.Interfaces.Simulator;

public sealed class SimulatorScenarioResult
{
    public string ScenarioName { get; init; } = string.Empty;
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; init; }
    public bool Passed => Checks.All(x => x.Passed);
    public int ProductionCount { get; init; }
    public int OkCount { get; init; }
    public int NgCount { get; init; }
    public int VisionNgAlarmCount { get; init; }
    public int MesVisionUploadTaskCount { get; init; }
    public bool FifthProductEjectorActuated { get; init; }
    public bool LineBlockedObserved { get; init; }
    public bool HeartbeatStrictlyIncreasing { get; init; }
    public bool TriggerIdMatched { get; init; }
    public IReadOnlyList<int> HeartbeatTrace { get; init; } = Array.Empty<int>();
    public IReadOnlyList<SimulatorScenarioProductTrace> ProductTraces { get; init; } = Array.Empty<SimulatorScenarioProductTrace>();
    public IReadOnlyList<SimulatorScenarioCheck> Checks { get; init; } = Array.Empty<SimulatorScenarioCheck>();
}

public sealed class SimulatorScenarioProductTrace
{
    public int Sequence { get; init; }
    public string ProductSn { get; init; } = string.Empty;
    public string TriggerId { get; init; } = string.Empty;
    public string ResultTriggerId { get; init; } = string.Empty;
    public string Result { get; init; } = string.Empty;
    public bool EjectorActuated { get; init; }
    public bool LineBlocked { get; init; }
}

public sealed class SimulatorScenarioCheck
{
    public string Name { get; init; } = string.Empty;
    public bool Passed { get; init; }
    public string Expected { get; init; } = string.Empty;
    public string Actual { get; init; } = string.Empty;
}
