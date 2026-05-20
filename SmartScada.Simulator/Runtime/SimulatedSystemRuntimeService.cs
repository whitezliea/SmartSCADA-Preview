using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatedSystemRuntimeService : ISystemRuntimeService
{
    private readonly ITagQueryService tagQueryService;
    private readonly ITagWriteService tagWriteService;
    private readonly IDeviceQueryService deviceQueryService;
    private readonly IVisionApplicationService visionService;
    private readonly IMesApplicationService mesService;

    public SimulatedSystemRuntimeService(
        ITagQueryService tagQueryService,
        ITagWriteService tagWriteService,
        IDeviceQueryService deviceQueryService,
        IVisionApplicationService visionService,
        IMesApplicationService mesService)
    {
        this.tagQueryService = tagQueryService;
        this.tagWriteService = tagWriteService;
        this.deviceQueryService = deviceQueryService;
        this.visionService = visionService;
        this.mesService = mesService;
    }

    public async Task<SystemState> GetCurrentStateAsync()
    {
        var runningTag = (await tagQueryService.GetAllTagsAsync())
            .FirstOrDefault(x => x.Name == "Machine.Running");

        var isRunning = runningTag?.CurrentValue.Value is bool value && value;
        var visionState = await visionService.GetVisionStateAsync();
        var plcStatus = await deviceQueryService.GetDeviceStatusAsync(new DeviceId("PLC-001"));

        return new SystemState
        {
            LineStatus = isRunning ? "Running" : "Stopped",
            PlcStatus = plcStatus == DeviceStatus.Offline ? "Offline" : "Online",
            VisionStatus = visionState.ToString(),
            MesStatus = "Connected",
            Timestamp = DateTime.UtcNow
        };
    }

    public Task<Result> RestartServiceAsync(string serviceName)
    {
        return Task.FromResult(Result.Success());
    }

    public async Task<Result> StartProductionAsync()
    {
        ScadaLogger.Debug("SystemRuntime: 启动生产 (Machine.Running=true)");
        await tagWriteService.WriteTagValueAsync("Machine.StartCommand", true);
        await tagWriteService.WriteTagValueAsync("Machine.Running", true);
        await tagWriteService.WriteTagValueAsync("Machine.StopCommand", false);
        return Result.Success();
    }

    public async Task<Result> StopProductionAsync()
    {
        ScadaLogger.Debug("SystemRuntime: 停止生产 (Machine.Running=false)");
        await tagWriteService.WriteTagValueAsync("Machine.StopCommand", true);
        await tagWriteService.WriteTagValueAsync("Machine.Running", false);
        await tagWriteService.WriteTagValueAsync("Machine.StartCommand", false);
        return Result.Success();
    }
}
