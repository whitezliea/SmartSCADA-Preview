using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Simulator;

public interface ISimulatorScenarioScriptRunner
{
    Task<Result<SimulatorScenarioResult>> RunTenProductsFifthNgAsync(
        CancellationToken cancellationToken = default);
}
