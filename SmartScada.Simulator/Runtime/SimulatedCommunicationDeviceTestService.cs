using SmartScada.Application.Interfaces.Communication;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatedCommunicationDeviceTestService : ICommunicationDeviceTestService
{
    public Task<CommunicationDeviceTestResult> TestDeviceConnectionAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new CommunicationDeviceTestResult(
            deviceId,
            deviceId,
            "Simulation",
            null,
            null,
            false,
            0,
            "当前为模拟器模式，测试连接不会访问真实 PLC。",
            "Simulation 模式拦截真实设备测试。",
            DateTime.UtcNow));
    }
}
