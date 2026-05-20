namespace SmartScada.Application.Interfaces.Simulator;

public sealed class SimulatorRuntimeSnapshot
{
    public bool IsRunning { get; init; }
    public long TickCount { get; init; }
    public DateTime? LastTickAt { get; init; }
    public string LineState { get; init; } = "Idle";
    public string CurrentWorkOrderNo { get; init; } = "-";
    public int TotalTagCount { get; init; }
    public int ChangedTagCountPerSecond { get; init; }
    public int GeneratedProducts { get; init; }
    public int InspectionCount { get; init; }
    public int OkCount { get; init; }
    public int NgCount { get; init; }
    public int ActiveAlarmCount { get; init; }
    public int MesQueueDepth { get; init; }
    public int HistorianQueueDepth { get; init; }
    public int DroppedHistoryCount { get; init; }
    public CommandHandshakeSnapshot StartCommand { get; init; } = CommandHandshakeSnapshot.Empty("Start");
    public CommandHandshakeSnapshot StopCommand { get; init; } = CommandHandshakeSnapshot.Empty("Stop");
    public CommandHandshakeSnapshot ResetCommand { get; init; } = CommandHandshakeSnapshot.Empty("Reset");
    public VisionHandshakeSnapshot VisionHandshake { get; init; } = new();
    public EjectorSnapshot Ejector { get; init; } = new();
    public StartConditionSnapshot StartCondition { get; init; } = new();
    public IReadOnlyList<WipProductSnapshot> WipProducts { get; init; } = Array.Empty<WipProductSnapshot>();
    public string LastScenario { get; init; } = "-";
    public string LastEvent { get; init; } = string.Empty;
    public SimulatorOptions Options { get; init; } = new();
}

public sealed class CommandHandshakeSnapshot
{
    public string Name { get; init; } = string.Empty;
    public bool Request { get; init; }
    public bool Ack { get; init; }
    public bool Done { get; init; }
    public bool Error { get; init; }
    public string ErrorCode { get; init; } = string.Empty;
    public string Phase { get; init; } = "Idle";
    public double ElapsedMs { get; init; }
    public bool Timeout { get; init; }

    public static CommandHandshakeSnapshot Empty(string name) => new()
    {
        Name = name,
        Phase = "Idle"
    };
}

public sealed class VisionHandshakeSnapshot
{
    public string TriggerId { get; init; } = "-";
    public string ProductSn { get; init; } = "-";
    public bool Trigger { get; init; }
    public bool Busy { get; init; }
    public bool Done { get; init; }
    public string Result { get; init; } = "-";
    public string ResultTriggerId { get; init; } = "-";
    public string Phase { get; init; } = "Idle";
    public double ElapsedMs { get; init; }
    public bool Timeout { get; init; }
    public string ErrorCode { get; init; } = string.Empty;
}

public sealed class EjectorSnapshot
{
    public bool Actuate { get; init; }
    public bool Home { get; init; } = true;
    public bool Done { get; init; }
    public bool Fault { get; init; }
    public bool LineBlocked { get; init; }
    public string BlockedReason { get; init; } = string.Empty;
    public int NgBinCount { get; init; }
    public string Phase { get; init; } = "Idle";
    public double BlockedDurationMs { get; init; }
}

public sealed class StartConditionSnapshot
{
    public bool PlcConnected { get; init; }
    public bool VisionOnline { get; init; }
    public bool MesOnline { get; init; }
    public bool WorkOrderLoaded { get; init; }
    public bool RecipeMatched { get; init; }
    public bool AutoMode { get; init; }
    public bool NoStopAlarm { get; init; } = true;
    public bool LineClear { get; init; } = true;
    public bool ReadyToStart { get; init; }
    public string RejectReason { get; init; } = string.Empty;
}

public sealed class WipProductSnapshot
{
    public string ProductSn { get; init; } = string.Empty;
    public string WorkOrderNo { get; init; } = string.Empty;
    public string Station { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string LastResult { get; init; } = string.Empty;
    public DateTime ArrivedAt { get; init; }
    public DateTime? LeftAt { get; init; }
}
