using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Mes;
using SmartScada.Domain.Tags;
using SmartScada.Domain.Vision;
using SmartScada.Simulator.MesSimulator;
using SmartScada.Simulator.PlcSimulator;
using SmartScada.Simulator.VisionSimulator;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatorControlService : ISimulatorControlService
{
    private readonly PlcSimulatorService plcSimulator;
    private readonly VisionSimulatorService visionSimulator;
    private readonly MesSimulatorService mesSimulator;
    private readonly IProductionContextService productionContext;
    private readonly IInspectionResultWorkflowService inspectionResultWorkflow;

    public int TickIntervalMs { get; private set; } = 500;
    public bool IsRunning { get; private set; } = true;

    public SimulatorControlService(
        PlcSimulatorService plcSimulator,
        VisionSimulatorService visionSimulator,
        MesSimulatorService mesSimulator,
        IProductionContextService productionContext,
        IInspectionResultWorkflowService inspectionResultWorkflow)
    {
        this.plcSimulator = plcSimulator;
        this.visionSimulator = visionSimulator;
        this.mesSimulator = mesSimulator;
        this.productionContext = productionContext;
        this.inspectionResultWorkflow = inspectionResultWorkflow;
        ScadaLogger.Debug("SimulatorControl initialized.");
    }

    public Task<Result> StartSimulatorAsync()
    {
        IsRunning = true;
        TickIntervalMs = 500;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> StopSimulatorAsync()
    {
        IsRunning = false;
        return Task.FromResult(Result.Success());
    }

    public async Task<Result> ResetSimulationAsync()
    {
        await RecoverPlcConnectionAsync();
        await RecoverDeviceFaultAsync();
        await ApplyImmediateStopSignalsAsync();
        await plcSimulator.WriteTagValueAsync("Production.Count", 0);
        await plcSimulator.WriteTagValueAsync("PLC.Heartbeat", 0);
        await plcSimulator.WriteTagValueAsync("Process.Temperature", 36.5);
        await plcSimulator.WriteTagValueAsync("Process.Pressure", 0.65);
        await plcSimulator.WriteTagValueAsync("Pressure.Value", 0.65);
        await plcSimulator.WriteTagValueAsync("Vision.Result", "IDLE");
        await plcSimulator.WriteTagValueAsync("Vision.Trigger", false);
        await plcSimulator.WriteTagValueAsync("Vision.TriggerId", string.Empty);
        await plcSimulator.WriteTagValueAsync("Vision.ProductSn", string.Empty);
        await plcSimulator.WriteTagValueAsync("Vision.Busy", false);
        await plcSimulator.WriteTagValueAsync("Vision.Done", false);
        await plcSimulator.WriteTagValueAsync("Vision.NgCode", string.Empty);
        await plcSimulator.WriteTagValueAsync("Vision.Error", false);
        await plcSimulator.WriteTagValueAsync("Vision.ErrorCode", string.Empty);
        await plcSimulator.WriteTagValueAsync("Vision.Timeout", false);
        await plcSimulator.WriteTagValueAsync("Vision.ResultTriggerId", string.Empty);
        await plcSimulator.WriteTagValueAsync("Photoeye.ProductPresent", false);
        await plcSimulator.WriteTagValueAsync("Line.Blocked", false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", string.Empty);
        await plcSimulator.WriteTagValueAsync("Line.Starved", false);
        await plcSimulator.WriteTagValueAsync("Ejector.Actuate", false);
        await plcSimulator.WriteTagValueAsync("Ejector.Home", true);
        await plcSimulator.WriteTagValueAsync("Ejector.Done", false);
        await plcSimulator.WriteTagValueAsync("Ejector.Fault", false);
        await plcSimulator.WriteTagValueAsync("NgBin.Count", 0);
        await plcSimulator.WriteTagValueAsync("NgBin.Full", false);
        await ClearCommandHandshakeTagsAsync();
        await plcSimulator.WriteTagValueAsync("Mes.Online", true);
        await plcSimulator.WriteTagValueAsync("Machine.AutoMode", true);
        await plcSimulator.WriteTagValueAsync("Machine.ReadyToStart", false);
        await plcSimulator.WriteTagValueAsync("Machine.StartRejectReason", string.Empty);
        await plcSimulator.WriteMultipleTagQualitiesAsync(
            new[]
            {
                "PLC.Heartbeat",
                "Machine.Running",
                "Line.Speed",
                "Conveyor01.Running",
                "Production.Count",
                "Pressure.Value",
                "Process.Pressure",
                "Process.Temperature"
            },
            TagQuality.Good);
        await RecoverPressureAsync();
        await RecoverMesUploadAsync();
        await productionContext.ResetAsync();
        await visionSimulator.ReconnectAsync();
        IsRunning = true;
        TickIntervalMs = 500;
        return Result.Success();
    }

    public async Task<Result> StartLineAsync()
    {
        var workOrder = await EnsureWorkOrderLoadedAsync();
        if (workOrder is not null)
        {
            await plcSimulator.WriteTagValueAsync("WorkOrder.Loaded", true);
            await plcSimulator.WriteTagValueAsync("WorkOrder.No", workOrder.WorkOrderNo);
            await plcSimulator.WriteTagValueAsync("WorkOrder.ProductCode", workOrder.ProductCode);
            await plcSimulator.WriteTagValueAsync("Mes.WorkOrder", workOrder.WorkOrderNo);
            await plcSimulator.WriteTagValueAsync("Recipe.SelectedId", workOrder.RecipeName);
            await plcSimulator.WriteTagValueAsync("Recipe.ActiveId", workOrder.RecipeName);
            await plcSimulator.WriteTagValueAsync("Recipe.MatchResult", true);
        }

        await plcSimulator.WriteTagValueAsync("Machine.AutoMode", true);
        await plcSimulator.WriteTagValueAsync("Machine.StartCommand", true);
        await plcSimulator.WriteTagValueAsync("Machine.StopCommand", false);
        await BeginCommandRequestAsync("Start");
        await plcSimulator.WriteTagValueAsync("Line.Blocked", false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", string.Empty);
        await plcSimulator.WriteTagValueAsync("Line.Starved", false);
        return Result.Success();
    }

    public async Task<Result> StopLineAsync()
    {
        await plcSimulator.WriteTagValueAsync("Machine.StopCommand", true);
        await plcSimulator.WriteTagValueAsync("Machine.StartCommand", false);
        await BeginCommandRequestAsync("Stop");
        return Result.Success();
    }

    public async Task<Result> IncreaseProductCountAsync()
    {
        var tags = await plcSimulator.GetAllTagsAsync();
        var countTag = tags.FirstOrDefault(x => x.Name == "Production.Count");
        var current = ReadInt32(countTag?.CurrentValue.Value);
        return await plcSimulator.WriteTagValueAsync("Production.Count", current + 1);
    }

    public async Task<Result> GenerateVisionOkAsync()
    {
        var triggerId = $"MANUAL-OK-{DateTime.UtcNow:HHmmssfff}";
        var result = await visionSimulator.GenerateInspectionResultAsync(InspectionStatus.Pass);
        if (result.IsSuccess)
        {
            await plcSimulator.WriteTagValueAsync("Vision.Trigger", false);
            await plcSimulator.WriteTagValueAsync("Vision.TriggerId", triggerId);
            await plcSimulator.WriteTagValueAsync("Vision.ProductSn", "MANUAL");
            await plcSimulator.WriteTagValueAsync("Vision.Busy", false);
            await plcSimulator.WriteTagValueAsync("Vision.Done", true);
            await plcSimulator.WriteTagValueAsync("Vision.Result", "OK");
            await plcSimulator.WriteTagValueAsync("Vision.NgCode", string.Empty);
            await plcSimulator.WriteTagValueAsync("Vision.ResultTriggerId", triggerId);
            var latest = await visionSimulator.GetLatestResultAsync();
            if (latest is not null)
                await inspectionResultWorkflow.HandleInspectionResultAsync(latest);
        }

        return result;
    }

    public async Task<Result> GenerateVisionNgAsync()
    {
        var triggerId = $"MANUAL-NG-{DateTime.UtcNow:HHmmssfff}";
        var result = await visionSimulator.GenerateInspectionResultAsync(InspectionStatus.Fail, "Scratch");
        if (result.IsSuccess)
        {
            await plcSimulator.WriteTagValueAsync("Vision.Trigger", false);
            await plcSimulator.WriteTagValueAsync("Vision.TriggerId", triggerId);
            await plcSimulator.WriteTagValueAsync("Vision.ProductSn", "MANUAL");
            await plcSimulator.WriteTagValueAsync("Vision.Busy", false);
            await plcSimulator.WriteTagValueAsync("Vision.Done", true);
            await plcSimulator.WriteTagValueAsync("Vision.Result", "NG");
            await plcSimulator.WriteTagValueAsync("Vision.NgCode", "Scratch");
            await plcSimulator.WriteTagValueAsync("Vision.ResultTriggerId", triggerId);
            await plcSimulator.WriteTagValueAsync("Line.Blocked", true);
            await plcSimulator.WriteTagValueAsync("Line.BlockedReason", "MANUAL_NG");
            await plcSimulator.WriteTagValueAsync("Ejector.Actuate", true);
            await plcSimulator.WriteTagValueAsync("Ejector.Home", false);
            var latest = await visionSimulator.GetLatestResultAsync();
            if (latest is not null)
                await inspectionResultWorkflow.HandleInspectionResultAsync(latest);
        }

        return result;
    }

    public Task<Result> TriggerPlcDisconnectAsync() =>
        plcSimulator.DisconnectAsync(new DeviceId("PLC-001"));

    public Task<Result> RecoverPlcConnectionAsync() =>
        RecoverPlcConnectionCoreAsync();

    public async Task<Result> TriggerDeviceFaultAsync()
    {
        await plcSimulator.WriteTagValueAsync("Conveyor01.Fault", true);
        await plcSimulator.WriteTagValueAsync("Line.Blocked", false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", string.Empty);
        await plcSimulator.WriteTagValueAsync("Line.Starved", false);
        return Result.Success();
    }

    public async Task<Result> RecoverDeviceFaultAsync()
    {
        await plcSimulator.WriteTagValueAsync("Conveyor01.Fault", false);
        await plcSimulator.WriteTagValueAsync("Line.Blocked", false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", string.Empty);
        await plcSimulator.WriteTagValueAsync("Line.Starved", false);
        await BeginCommandRequestAsync("Reset");
        return Result.Success();
    }

    public async Task<Result> TriggerPressureHighAsync()
    {
        await plcSimulator.WriteTagValueAsync("Pressure.Value", 0.85);
        await plcSimulator.WriteTagValueAsync("Process.Pressure", 0.85);
        return Result.Success();
    }

    public async Task<Result> RecoverPressureAsync()
    {
        await plcSimulator.WriteTagValueAsync("Pressure.Value", 0.65);
        await plcSimulator.WriteTagValueAsync("Process.Pressure", 0.65);
        return Result.Success();
    }

    public Task<Result> TriggerMesUploadFailureAsync()
    {
        mesSimulator.EnableUploadFailureMode();
        _ = plcSimulator.WriteTagValueAsync("Mes.Online", false);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> RecoverMesUploadAsync()
    {
        mesSimulator.DisableUploadFailureMode();
        _ = plcSimulator.WriteTagValueAsync("Mes.Online", true);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> WriteManualTagAsync(string tagName, object value) =>
        plcSimulator.WriteTagValueAsync(tagName, value);

    public async Task<Result> RunFullDemoScenarioAsync()
    {
        await StartSimulatorAsync();
        await EnsureWorkOrderLoadedAsync();
        await StartLineAsync();
        await IncreaseProductCountAsync();
        await GenerateVisionOkAsync();
        await GenerateVisionNgAsync();
        await TriggerDeviceFaultAsync();
        await TriggerPressureHighAsync();
        await RecoverDeviceFaultAsync();
        await RecoverPressureAsync();
        return Result.Success();
    }

    private async Task<WorkOrder?> EnsureWorkOrderLoadedAsync()
    {
        var workOrder = await productionContext.GetCurrentWorkOrderAsync();
        if (workOrder is not null)
            return workOrder;

        workOrder = await mesSimulator.FetchCurrentWorkOrderAsync();
        if (workOrder is not null)
            await productionContext.SetCurrentWorkOrderAsync(workOrder);

        return workOrder;
    }

    private async Task BeginCommandRequestAsync(string commandName)
    {
        await plcSimulator.WriteTagValueAsync($"Command.{commandName}.Request", true);
        await plcSimulator.WriteTagValueAsync($"Command.{commandName}.Ack", false);
        await plcSimulator.WriteTagValueAsync($"Command.{commandName}.Done", false);
        await plcSimulator.WriteTagValueAsync($"Command.{commandName}.Error", false);
        await plcSimulator.WriteTagValueAsync($"Command.{commandName}.ErrorCode", string.Empty);
    }

    private async Task ClearCommandHandshakeTagsAsync()
    {
        foreach (var command in new[] { "Start", "Stop", "Reset" })
        {
            await plcSimulator.WriteTagValueAsync($"Command.{command}.Request", false);
            await plcSimulator.WriteTagValueAsync($"Command.{command}.Ack", false);
            await plcSimulator.WriteTagValueAsync($"Command.{command}.Done", false);
            await plcSimulator.WriteTagValueAsync($"Command.{command}.Error", false);
            await plcSimulator.WriteTagValueAsync($"Command.{command}.ErrorCode", string.Empty);
        }

        await plcSimulator.WriteTagValueAsync("Machine.StartCommand", false);
        await plcSimulator.WriteTagValueAsync("Machine.StopCommand", false);
    }

    private async Task ApplyImmediateStopSignalsAsync()
    {
        await plcSimulator.WriteTagValueAsync("Machine.Running", false);
        await plcSimulator.WriteTagValueAsync("Line.Speed", 0.0);
        await plcSimulator.WriteTagValueAsync("Conveyor01.Speed", 0.0);
        await plcSimulator.WriteTagValueAsync("Conveyor01.Running", false);
        await plcSimulator.WriteTagValueAsync("Photoeye.ProductPresent", false);
        await plcSimulator.WriteTagValueAsync("Vision.Trigger", false);
        await plcSimulator.WriteTagValueAsync("Vision.Busy", false);
    }

    private static int ReadInt32(object? value)
    {
        return value switch
        {
            int i => i,
            long l => (int)l,
            double d => (int)d,
            string s when int.TryParse(s, out var parsed) => parsed,
            _ => 0
        };
    }

    private async Task<Result> RecoverPlcConnectionCoreAsync()
    {
        var result = await plcSimulator.ConnectAsync(new DeviceId("PLC-001"));
        if (result.IsSuccess)
        {
            await plcSimulator.WriteMultipleTagQualitiesAsync(
                new[]
                {
                    "PLC.Heartbeat",
                    "Machine.Running",
                    "Line.Speed",
                    "Conveyor01.Running",
                    "Production.Count",
                    "Pressure.Value",
                    "Process.Pressure",
                    "Process.Temperature"
                },
                TagQuality.Good);
        }

        return result;
    }
}
