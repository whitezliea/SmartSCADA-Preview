namespace SmartScada.Application.Interfaces.Simulator;

public interface ISimulatorConnectionControlService
{
    Task<SimulatorConnectionResult> MockConnectAsync(
        string target,
        CancellationToken cancellationToken = default);
}

public sealed record SimulatorConnectionResult(
    string Target,
    bool IsSuccess,
    string Message,
    DateTime ConnectedAt);

