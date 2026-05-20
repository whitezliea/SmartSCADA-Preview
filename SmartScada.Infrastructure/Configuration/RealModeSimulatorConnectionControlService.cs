using SmartScada.Application.Interfaces.Simulator;

namespace SmartScada.Infrastructure.Configuration;

public sealed class RealModeSimulatorConnectionControlService : ISimulatorConnectionControlService
{
    public Task<SimulatorConnectionResult> MockConnectAsync(
        string target,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new SimulatorConnectionResult(
            string.IsNullOrWhiteSpace(target) ? "PLC" : target,
            false,
            "当前为真实设备模式，MOCK连接不修改模拟器内存。",
            DateTime.UtcNow));
    }
}

