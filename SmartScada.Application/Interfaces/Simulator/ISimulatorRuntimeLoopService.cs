using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Simulator;

public interface ISimulatorRuntimeLoopService
{
    Task<Result> StartAsync(CancellationToken cancellationToken = default);
    Task<Result> StopAsync(CancellationToken cancellationToken = default);
    Task<Result> ResetMetricsAsync(CancellationToken cancellationToken = default);
    Task<Result> UpdateOptionsAsync(SimulatorOptions options, CancellationToken cancellationToken = default);
    Task<SimulatorRuntimeSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
