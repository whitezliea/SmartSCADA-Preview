using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;

namespace SmartScada.Infrastructure.Runtime;

public sealed class SystemRuntimeService : ISystemRuntimeService
{
    private readonly ICommunicationRuntimeService communicationRuntimeService;
    private readonly ITagQueryService tagQueryService;
    private readonly IDeviceQueryService deviceQueryService;
    private readonly IDeviceCommandService deviceCommandService;
    private readonly IVisionApplicationService visionService;
    private readonly IMesApplicationService mesService;

    public SystemRuntimeService(
        ICommunicationRuntimeService communicationRuntimeService,
        ITagQueryService tagQueryService,
        IDeviceQueryService deviceQueryService,
        IDeviceCommandService deviceCommandService,
        IVisionApplicationService visionService,
        IMesApplicationService mesService)
    {
        this.communicationRuntimeService = communicationRuntimeService;
        this.tagQueryService = tagQueryService;
        this.deviceQueryService = deviceQueryService;
        this.deviceCommandService = deviceCommandService;
        this.visionService = visionService;
        this.mesService = mesService;
    }

    public async Task<SystemState> GetCurrentStateAsync()
    {
        var tags = await tagQueryService.GetAllTagsAsync();
        var runningTag = tags.FirstOrDefault(x => x.Name == "Machine.Running");
        var isRunning = runningTag?.CurrentValue.Value is bool value && value;
        var visionState = await visionService.GetVisionStateAsync();
        var plcStatus = await deviceQueryService.GetDeviceStatusAsync(new DeviceId("PLC-001"));
        var mesResult = await mesService.TestConnectionAsync();

        return new SystemState
        {
            LineStatus = isRunning ? "Running" : "Stopped",
            PlcStatus = plcStatus == DeviceStatus.Offline ? "Offline" : "Online",
            VisionStatus = visionState.ToString(),
            MesStatus = mesResult.IsSuccess ? "Connected" : "Disconnected",
            Timestamp = DateTime.UtcNow
        };
    }

    public async Task<Result> StartProductionAsync()
    {
        if (!communicationRuntimeService.IsRunning)
            await communicationRuntimeService.StartAsync();

        return await deviceCommandService.SendCommandAsync(
            new DeviceId("PLC-001"),
            new DeviceCommand("Start"));
    }

    public Task<Result> StopProductionAsync() =>
        deviceCommandService.SendCommandAsync(
            new DeviceId("PLC-001"),
            new DeviceCommand("Stop"));

    public async Task<Result> RestartServiceAsync(string serviceName)
    {
        if (!string.Equals(serviceName, "Communication", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(serviceName, "PLC", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure($"Unsupported runtime service '{serviceName}'.");
        }

        await communicationRuntimeService.StopAsync();
        await communicationRuntimeService.StartAsync();
        return Result.Success();
    }
}
