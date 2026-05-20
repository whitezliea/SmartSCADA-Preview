using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Simulator;

public interface ISimulatorControlService
{
    int TickIntervalMs { get; }
    bool IsRunning { get; }

    Task<Result> StartSimulatorAsync();
    Task<Result> StopSimulatorAsync();
    Task<Result> ResetSimulationAsync();

    Task<Result> StartLineAsync();
    Task<Result> StopLineAsync();
    Task<Result> IncreaseProductCountAsync();
    Task<Result> GenerateVisionOkAsync();
    Task<Result> GenerateVisionNgAsync();

    Task<Result> TriggerPlcDisconnectAsync();
    Task<Result> RecoverPlcConnectionAsync();
    Task<Result> TriggerDeviceFaultAsync();
    Task<Result> RecoverDeviceFaultAsync();
    Task<Result> TriggerPressureHighAsync();
    Task<Result> RecoverPressureAsync();
    Task<Result> TriggerMesUploadFailureAsync();
    Task<Result> RecoverMesUploadAsync();

    Task<Result> WriteManualTagAsync(string tagName, object value);
    Task<Result> RunFullDemoScenarioAsync();
}
