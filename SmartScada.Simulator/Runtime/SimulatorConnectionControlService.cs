using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Domain.Devices;
using SmartScada.Simulator.MesSimulator;
using SmartScada.Simulator.PlcSimulator;
using SmartScada.Simulator.VisionSimulator;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatorConnectionControlService : ISimulatorConnectionControlService
{
    private readonly PlcSimulatorService plcSimulatorService;
    private readonly VisionSimulatorService visionSimulatorService;
    private readonly MesSimulatorService mesSimulatorService;

    public SimulatorConnectionControlService(
        PlcSimulatorService plcSimulatorService,
        VisionSimulatorService visionSimulatorService,
        MesSimulatorService mesSimulatorService)
    {
        this.plcSimulatorService = plcSimulatorService;
        this.visionSimulatorService = visionSimulatorService;
        this.mesSimulatorService = mesSimulatorService;
    }

    public async Task<SimulatorConnectionResult> MockConnectAsync(
        string target,
        CancellationToken cancellationToken = default)
    {
        var normalizedTarget = string.IsNullOrWhiteSpace(target) ? "PLC" : target.Trim();

        if (IsTarget(normalizedTarget, "PLC") || IsTarget(normalizedTarget, "All"))
        {
            var devices = await plcSimulatorService.GetAllDevicesAsync();
            foreach (var device in devices.Where(x => x.Type == DeviceType.PLC))
                await plcSimulatorService.ConnectAsync(device.Id);
        }

        if (IsTarget(normalizedTarget, "Vision") || IsTarget(normalizedTarget, "All"))
            await visionSimulatorService.ReconnectAsync();

        if (IsTarget(normalizedTarget, "MES") || IsTarget(normalizedTarget, "All"))
            await mesSimulatorService.TestConnectionAsync();

        return new SimulatorConnectionResult(
            normalizedTarget,
            true,
            $"模拟器 {normalizedTarget} 已连接，操作只修改模拟运行内存。",
            DateTime.UtcNow);
    }

    private static bool IsTarget(string actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
}

