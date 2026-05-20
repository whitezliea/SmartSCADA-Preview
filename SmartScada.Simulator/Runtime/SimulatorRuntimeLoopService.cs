using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.History;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Domain.Vision;
using SmartScada.Simulator.PlcSimulator;
using SmartScada.Simulator.VisionSimulator;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatorRuntimeLoopService : ISimulatorRuntimeLoopService
{
    private static readonly string[] CriticalPlcTags =
    {
        "PLC.Heartbeat",
        "Machine.Running",
        "Line.Speed",
        "Conveyor01.Running",
        "Production.Count",
        "Pressure.Value",
        "Process.Pressure",
        "Process.Temperature"
    };

    private readonly PlcSimulatorService plcSimulator;
    private readonly VisionSimulatorService visionSimulator;
    private readonly IInspectionResultWorkflowService inspectionResultWorkflow;
    private readonly IProductionContextService productionContext;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly IMesUploadQueueDiagnostics? mesQueueDiagnostics;
    private readonly IHistorianQueueDiagnostics? historianQueueDiagnostics;
    private readonly object syncRoot = new();

    private readonly CommandHandshakeState startCommand = new("Start");
    private readonly CommandHandshakeState stopCommand = new("Stop");
    private readonly CommandHandshakeState resetCommand = new("Reset");
    private readonly List<WipProductState> wipProducts = new();

    private SimulatorOptions options = new();
    private CancellationTokenSource? loopCts;
    private Task? loopTask;
    private Random random = Random.Shared;
    private SimulatorLineState lineState = SimulatorLineState.Idle;
    private DateTime? stateChangedAt;
    private DateTime? lastTickAt;
    private DateTime lastProductionAt = DateTime.UtcNow;
    private DateTime lastVisionTriggerAt = DateTime.MinValue;
    private DateTime lastChangedRateWindowAt = DateTime.UtcNow;
    private DateTime? visionBusyAt;
    private DateTime? visionCompleteAt;
    private DateTime? visionClearAt;
    private InspectionStatus pendingVisionStatus = InspectionStatus.Pass;
    private string? pendingVisionDefect;
    private string pendingVisionTriggerId = string.Empty;
    private string pendingProductSn = string.Empty;
    private VisionHandshakePhase visionPhase = VisionHandshakePhase.Idle;
    private DateTime? visionPhaseStartedAt;
    private DateTime? ejectorCompleteAt;
    private DateTime? ejectorClearAt;
    private DateTime? ejectorStartedAt;
    private EjectorPhase ejectorPhase = EjectorPhase.Idle;
    private string ejectingProductSn = string.Empty;
    private long tickCount;
    private int generatedProducts;
    private int inspectionCount;
    private int okCount;
    private int ngCount;
    private int heartbeat;
    private int productSequence;
    private int changedTagsInCurrentSecond;
    private int changedTagCountPerSecond;
    private int activeAlarmCount;
    private int totalTagCount;
    private int mesQueueDepth;
    private int historianQueueDepth;
    private int droppedHistoryCount;
    private string currentWorkOrderNo = "-";
    private string lastScenario = "-";
    private string lastEvent = "Continuous simulator ready";
    private StartConditionSnapshot latestStartCondition = new();

    public SimulatorRuntimeLoopService(
        PlcSimulatorService plcSimulator,
        VisionSimulatorService visionSimulator,
        IInspectionResultWorkflowService inspectionResultWorkflow,
        IProductionContextService productionContext,
        IAlarmQueryService alarmQueryService,
        IMesUploadQueueDiagnostics? mesQueueDiagnostics = null,
        IHistorianQueueDiagnostics? historianQueueDiagnostics = null)
    {
        this.plcSimulator = plcSimulator;
        this.visionSimulator = visionSimulator;
        this.inspectionResultWorkflow = inspectionResultWorkflow;
        this.productionContext = productionContext;
        this.alarmQueryService = alarmQueryService;
        this.mesQueueDiagnostics = mesQueueDiagnostics;
        this.historianQueueDiagnostics = historianQueueDiagnostics;
    }

    public Task<Result> StartAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            if (loopTask is not null && !loopTask.IsCompleted)
                return Task.FromResult(Result.Success());

            loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            loopTask = RunLoopAsync(loopCts.Token);
            lastEvent = "Continuous simulation started";
            lastScenario = "RuntimeStarted";
        }

        return Task.FromResult(Result.Success());
    }

    public async Task<Result> StopAsync(CancellationToken cancellationToken = default)
    {
        CancellationTokenSource? cts;
        Task? task;

        lock (syncRoot)
        {
            cts = loopCts;
            task = loopTask;
            loopCts = null;
            loopTask = null;
            lastEvent = "Continuous simulation stopped";
            lastScenario = "RuntimeStopped";
        }

        if (cts is not null)
        {
            cts.Cancel();
            if (task is not null)
            {
                try
                {
                    await task.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            cts.Dispose();
        }

        return Result.Success();
    }

    public Task<Result> ResetMetricsAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            lineState = SimulatorLineState.Idle;
            stateChangedAt = null;
            ResetVisionHandshake();
            ResetEjectorState();
            startCommand.Reset();
            stopCommand.Reset();
            resetCommand.Reset();
            wipProducts.Clear();
            tickCount = 0;
            generatedProducts = 0;
            inspectionCount = 0;
            okCount = 0;
            ngCount = 0;
            heartbeat = 0;
            productSequence = 0;
            lastVisionTriggerAt = DateTime.MinValue;
            changedTagsInCurrentSecond = 0;
            changedTagCountPerSecond = 0;
            activeAlarmCount = 0;
            totalTagCount = 0;
            mesQueueDepth = 0;
            historianQueueDepth = 0;
            droppedHistoryCount = 0;
            currentWorkOrderNo = "-";
            lastTickAt = null;
            lastChangedRateWindowAt = DateTime.UtcNow;
            lastScenario = "MetricsReset";
            lastEvent = "Continuous simulator metrics reset";
            latestStartCondition = new StartConditionSnapshot();
        }

        return Task.FromResult(Result.Success());
    }

    public Task<Result> UpdateOptionsAsync(SimulatorOptions options, CancellationToken cancellationToken = default)
    {
        if (options.TickIntervalMs < 200)
            return Task.FromResult(Result.Failure("Tick interval must be at least 200ms."));

        if (options.ProductionIntervalMs < options.TickIntervalMs)
            return Task.FromResult(Result.Failure("Production interval must be greater than or equal to the tick interval."));

        if (options.VisionIntervalMs < options.TickIntervalMs)
            return Task.FromResult(Result.Failure("Vision interval must be greater than or equal to the tick interval."));

        if (options.CycleJitterMs < 0)
            return Task.FromResult(Result.Failure("Cycle jitter cannot be negative."));

        if (options.TagCount < 0)
            return Task.FromResult(Result.Failure("Tag count cannot be negative."));

        if (options.AnalogChangeRate is < 0 or > 1)
            return Task.FromResult(Result.Failure("Analog change rate must be between 0 and 1."));

        if (options.AnalogDeadband < 0)
            return Task.FromResult(Result.Failure("Analog deadband cannot be negative."));

        if (options.CommunicationFaultRate is < 0 or > 1)
            return Task.FromResult(Result.Failure("Communication fault rate must be between 0 and 1."));

        if (options.OkRate is < 0 or > 1)
            return Task.FromResult(Result.Failure("OK rate must be between 0 and 1."));

        lock (syncRoot)
        {
            this.options = options;
            random = options.RandomSeed.HasValue
                ? new Random(options.RandomSeed.Value)
                : Random.Shared;
            lastEvent = $"Simulation options updated: {options.LoadProfileName}";
            lastScenario = "OptionsUpdated";
        }

        return Task.FromResult(Result.Success());
    }

    public Task<SimulatorRuntimeSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            return Task.FromResult(new SimulatorRuntimeSnapshot
            {
                IsRunning = loopTask is not null && !loopTask.IsCompleted,
                TickCount = tickCount,
                LastTickAt = lastTickAt,
                LineState = lineState.ToString(),
                CurrentWorkOrderNo = currentWorkOrderNo,
                TotalTagCount = totalTagCount,
                ChangedTagCountPerSecond = changedTagCountPerSecond,
                GeneratedProducts = generatedProducts,
                InspectionCount = inspectionCount,
                OkCount = okCount,
                NgCount = ngCount,
                ActiveAlarmCount = activeAlarmCount,
                MesQueueDepth = mesQueueDepth,
                HistorianQueueDepth = historianQueueDepth,
                DroppedHistoryCount = droppedHistoryCount,
                StartCommand = startCommand.ToSnapshot(),
                StopCommand = stopCommand.ToSnapshot(),
                ResetCommand = resetCommand.ToSnapshot(),
                VisionHandshake = CreateVisionSnapshot(),
                Ejector = CreateEjectorSnapshot(),
                StartCondition = latestStartCondition,
                WipProducts = wipProducts
                    .OrderByDescending(x => x.ArrivedAt)
                    .Take(10)
                    .Select(x => x.ToSnapshot())
                    .ToArray(),
                LastScenario = lastScenario,
                LastEvent = lastEvent,
                Options = options
            });
        }
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var currentOptions = GetOptions();
            await TickAsync(currentOptions, cancellationToken).ConfigureAwait(false);
            await Task.Delay(currentOptions.TickIntervalMs, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task TickAsync(SimulatorOptions currentOptions, CancellationToken cancellationToken)
    {
        lock (syncRoot)
        {
            tickCount++;
            lastTickAt = DateTime.UtcNow;
        }

        var tags = (await plcSimulator.GetAllTagsAsync().ConfigureAwait(false))
            .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

        lock (syncRoot)
            totalTagCount = tags.Count;

        await RefreshContextMetricsAsync(cancellationToken).ConfigureAwait(false);
        await UpdateChangedRateWindowAsync().ConfigureAwait(false);

        if (!await IsPlcConnectedAsync().ConfigureAwait(false))
        {
            await HandlePlcDisconnectedAsync(tags).ConfigureAwait(false);
            return;
        }

        await RestoreCriticalTagQualityAsync().ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "PLC.Heartbeat", ++heartbeat).ConfigureAwait(false);

        if (ShouldInjectCommunicationQualityFault(currentOptions))
        {
            await plcSimulator.WriteMultipleTagQualitiesAsync(CriticalPlcTags, TagQuality.Uncertain)
                .ConfigureAwait(false);
            SetLastEvent("Temporary communication quality degradation injected", "CommunicationDegraded");
        }

        var startCondition = await EvaluateStartConditionAsync(tags, cancellationToken).ConfigureAwait(false);
        await ProcessCommandHandshakesAsync(tags, startCondition).ConfigureAwait(false);
        await EvaluateLineStateAsync(tags).ConfigureAwait(false);
        await ProcessEjectorAsync(tags).ConfigureAwait(false);
        await GeneratePlcProcessDataAsync(tags, currentOptions).ConfigureAwait(false);

        if (currentOptions.AutoGenerateVisionResult)
            await AdvanceVisionHandshakeAsync(tags, currentOptions, cancellationToken).ConfigureAwait(false);

        await RefreshContextMetricsAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<StartConditionSnapshot> EvaluateStartConditionAsync(
        Dictionary<string, Tag> tags,
        CancellationToken cancellationToken)
    {
        var workOrder = await productionContext.GetCurrentWorkOrderAsync(cancellationToken).ConfigureAwait(false);
        var plcConnected = await IsPlcConnectedAsync().ConfigureAwait(false);
        var selectedRecipe = ReadString(tags, "Recipe.SelectedId");
        var activeRecipe = ReadString(tags, "Recipe.ActiveId");
        var expectedRecipe = workOrder?.RecipeName ?? selectedRecipe;
        var recipeMatched = !string.IsNullOrWhiteSpace(expectedRecipe) &&
            string.Equals(selectedRecipe, expectedRecipe, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(activeRecipe, selectedRecipe, StringComparison.OrdinalIgnoreCase);
        var noStopAlarm = !ReadBool(tags, "Conveyor01.Fault") && !ReadBool(tags, "Ejector.Fault");
        var lineClear = !ReadBool(tags, "Line.Blocked") && !ReadBool(tags, "Line.Starved");

        var reasons = new List<string>();
        if (!plcConnected) reasons.Add("PLC disconnected");
        if (!ReadBool(tags, "Vision01.Running")) reasons.Add("Vision offline");
        if (!ReadBool(tags, "Mes.Online")) reasons.Add("MES offline");
        if (workOrder is null) reasons.Add("No work order");
        if (!recipeMatched) reasons.Add("Recipe mismatch");
        if (!ReadBool(tags, "Machine.AutoMode")) reasons.Add("Machine not in auto mode");
        if (!noStopAlarm) reasons.Add("Stop alarm or fault active");
        if (!lineClear) reasons.Add("Line blocked or starved");

        var snapshot = new StartConditionSnapshot
        {
            PlcConnected = plcConnected,
            VisionOnline = ReadBool(tags, "Vision01.Running"),
            MesOnline = ReadBool(tags, "Mes.Online"),
            WorkOrderLoaded = workOrder is not null,
            RecipeMatched = recipeMatched,
            AutoMode = ReadBool(tags, "Machine.AutoMode"),
            NoStopAlarm = noStopAlarm,
            LineClear = lineClear,
            ReadyToStart = reasons.Count == 0,
            RejectReason = string.Join("; ", reasons)
        };

        await WriteIfChangedAsync(tags, "Machine.ReadyToStart", snapshot.ReadyToStart).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Machine.StartRejectReason", snapshot.RejectReason).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Recipe.MatchResult", recipeMatched).ConfigureAwait(false);

        lock (syncRoot)
            latestStartCondition = snapshot;

        return snapshot;
    }

    private async Task ProcessCommandHandshakesAsync(
        Dictionary<string, Tag> tags,
        StartConditionSnapshot startCondition)
    {
        await ProcessCommandHandshakeAsync(tags, startCommand, startCondition).ConfigureAwait(false);
        await ProcessCommandHandshakeAsync(tags, stopCommand, startCondition).ConfigureAwait(false);
        await ProcessCommandHandshakeAsync(tags, resetCommand, startCondition).ConfigureAwait(false);
    }

    private async Task ProcessCommandHandshakeAsync(
        Dictionary<string, Tag> tags,
        CommandHandshakeState command,
        StartConditionSnapshot startCondition)
    {
        var now = DateTime.UtcNow;
        var request = ReadBool(tags, $"Command.{command.Name}.Request") ||
            ReadLegacyCommandRequest(tags, command.Name);

        if (request && command.Phase == CommandHandshakePhase.Idle)
        {
            command.Begin(now);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Ack", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Done", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Error", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.ErrorCode", string.Empty).ConfigureAwait(false);
            SetLastEvent($"{command.Name} request accepted by simulated PLC", $"{command.Name}Request");
        }

        if (command.Phase == CommandHandshakePhase.Idle)
            return;

        if (now - command.StartedAt > TimeSpan.FromSeconds(5) &&
            command.Phase is CommandHandshakePhase.Acknowledging or CommandHandshakePhase.Executing)
        {
            command.Fail("COMMAND_TIMEOUT", now);
            await WriteCommandErrorAsync(tags, command).ConfigureAwait(false);
            return;
        }

        if (command.Phase == CommandHandshakePhase.Acknowledging &&
            now >= command.AckAt)
        {
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Ack", true).ConfigureAwait(false);
            command.MarkExecuting(now);
        }

        if (command.Phase == CommandHandshakePhase.Executing &&
            now >= command.DoneAt)
        {
            var result = command.Name switch
            {
                "Start" when !startCondition.ReadyToStart => ("START_REJECTED", startCondition.RejectReason),
                "Start" => await ApplyStartCommandAsync(tags).ConfigureAwait(false),
                "Stop" => await ApplyStopCommandAsync(tags).ConfigureAwait(false),
                "Reset" => await ApplyResetCommandAsync(tags).ConfigureAwait(false),
                _ => (string.Empty, string.Empty)
            };

            if (!string.IsNullOrWhiteSpace(result.Item1))
            {
                command.Fail(result.Item1, now);
                await WriteCommandErrorAsync(tags, command, result.Item2).ConfigureAwait(false);
                return;
            }

            command.Complete(now);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Done", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, $"Command.{command.Name}.Request", false).ConfigureAwait(false);
            await WriteLegacyCommandRequestAsync(tags, command.Name, false).ConfigureAwait(false);
            SetLastEvent($"{command.Name} command done", $"{command.Name}Done");
        }

        if (command.Phase is CommandHandshakePhase.Completed or CommandHandshakePhase.Error &&
            command.ClearAt.HasValue &&
            now >= command.ClearAt.Value)
        {
            await ClearCommandHandshakeTagsAsync(tags, command.Name).ConfigureAwait(false);
            command.Reset();
        }
    }

    private async Task<(string ErrorCode, string Message)> ApplyStartCommandAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Machine.Running", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Blocked", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Starved", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.BlockedReason", string.Empty).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", true).ConfigureAwait(false);
        await plcSimulator.SendCommandAsync(new DeviceId("CONVEYOR-001"), new DeviceCommand("Start")).ConfigureAwait(false);
        return (string.Empty, string.Empty);
    }

    private async Task<(string ErrorCode, string Message)> ApplyStopCommandAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Machine.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Trigger", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        await plcSimulator.SendCommandAsync(new DeviceId("CONVEYOR-001"), new DeviceCommand("Stop")).ConfigureAwait(false);
        return (string.Empty, string.Empty);
    }

    private async Task<(string ErrorCode, string Message)> ApplyResetCommandAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Conveyor01.Fault", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Fault", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Blocked", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Starved", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.BlockedReason", string.Empty).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Actuate", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Home", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Done", false).ConfigureAwait(false);
        await plcSimulator.SendCommandAsync(new DeviceId("CONVEYOR-001"), new DeviceCommand("Reset")).ConfigureAwait(false);
        ResetEjectorState();
        return (string.Empty, string.Empty);
    }

    private async Task WriteCommandErrorAsync(
        Dictionary<string, Tag> tags,
        CommandHandshakeState command,
        string? message = null)
    {
        await WriteIfChangedAsync(tags, $"Command.{command.Name}.Error", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{command.Name}.ErrorCode", command.ErrorCode).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{command.Name}.Request", false).ConfigureAwait(false);
        await WriteLegacyCommandRequestAsync(tags, command.Name, false).ConfigureAwait(false);
        if (command.Name == "Start")
            await WriteIfChangedAsync(tags, "Machine.StartRejectReason", message ?? command.ErrorCode).ConfigureAwait(false);

        SetLastEvent($"{command.Name} command failed: {command.ErrorCode}", $"{command.Name}Failed");
    }

    private async Task ClearCommandHandshakeTagsAsync(Dictionary<string, Tag> tags, string commandName)
    {
        await WriteIfChangedAsync(tags, $"Command.{commandName}.Request", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{commandName}.Ack", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{commandName}.Done", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{commandName}.Error", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, $"Command.{commandName}.ErrorCode", string.Empty).ConfigureAwait(false);
    }

    private async Task EvaluateLineStateAsync(Dictionary<string, Tag> tags)
    {
        var nextState = SimulatorLineState.Idle;

        if (ReadBool(tags, "Conveyor01.Fault") || ReadBool(tags, "Ejector.Fault"))
            nextState = SimulatorLineState.Faulted;
        else if (ReadBool(tags, "Line.Blocked"))
            nextState = SimulatorLineState.Blocked;
        else if (ReadBool(tags, "Line.Starved"))
            nextState = SimulatorLineState.Starved;
        else if (ReadBool(tags, "Machine.Running"))
            nextState = lineState == SimulatorLineState.Idle
                ? SimulatorLineState.Starting
                : SimulatorLineState.Running;
        else if (lineState is SimulatorLineState.Running or SimulatorLineState.Starting or SimulatorLineState.Blocked)
            nextState = SimulatorLineState.Stopping;

        if (nextState == SimulatorLineState.Starting &&
            stateChangedAt.HasValue &&
            DateTime.UtcNow - stateChangedAt.Value > TimeSpan.FromSeconds(1))
        {
            nextState = SimulatorLineState.Running;
        }

        if (nextState == SimulatorLineState.Stopping &&
            stateChangedAt.HasValue &&
            DateTime.UtcNow - stateChangedAt.Value > TimeSpan.FromSeconds(1))
        {
            nextState = SimulatorLineState.Idle;
        }

        SetLineState(nextState);
        await Task.CompletedTask;
    }

    private async Task GeneratePlcProcessDataAsync(
        Dictionary<string, Tag> tags,
        SimulatorOptions currentOptions)
    {
        switch (lineState)
        {
            case SimulatorLineState.Idle:
                await WriteStoppedSignalsAsync(tags).ConfigureAwait(false);
                return;

            case SimulatorLineState.Starting:
                await WriteRunningSignalsAsync(tags, 0.6, 0.62, 35.8, currentOptions).ConfigureAwait(false);
                SetLastEvent("Line is starting", "LineStarting");
                return;

            case SimulatorLineState.Stopping:
                await WriteRunningSignalsAsync(tags, 0.3, 0.6, 35.5, currentOptions).ConfigureAwait(false);
                SetLastEvent("Line is stopping", "LineStopping");
                return;

            case SimulatorLineState.Faulted:
                await WriteFaultedSignalsAsync(tags).ConfigureAwait(false);
                return;

            case SimulatorLineState.Blocked:
                await WriteRunningSignalsAsync(tags, 0.25, 0.86, 39.0, currentOptions).ConfigureAwait(false);
                SetLastEvent("Line blocked: product flow paused for NG eject", "LineBlocked");
                return;

            case SimulatorLineState.Starved:
                await WriteRunningSignalsAsync(tags, 0.45, 0.45, 35.0, currentOptions).ConfigureAwait(false);
                SetLastEvent("Line starved: product flow paused", "LineStarved");
                return;
        }

        await WriteRunningSignalsAsync(tags, 1.2, 0.65, 36.5, currentOptions).ConfigureAwait(false);

        if (DateTime.UtcNow - lastProductionAt < GetProductionInterval(currentOptions))
            return;

        await GenerateProductAsync(tags, currentOptions).ConfigureAwait(false);
        lastProductionAt = DateTime.UtcNow;
    }

    private async Task GenerateProductAsync(
        Dictionary<string, Tag> tags,
        SimulatorOptions currentOptions)
    {
        if (visionPhase != VisionHandshakePhase.Idle || ejectorPhase != EjectorPhase.Idle)
            return;

        var countTag = tags.GetValueOrDefault("Production.Count");
        var current = ReadInt32(countTag?.CurrentValue.Value);
        productSequence++;

        await WriteIfChangedAsync(tags, "Production.Count", current + 1).ConfigureAwait(false);
        await PulseProductArrivedAsync(tags).ConfigureAwait(false);

        lock (syncRoot)
            generatedProducts++;

        if (currentOptions.AutoGenerateVisionResult)
            await StartVisionCycleAsync(tags, currentOptions).ConfigureAwait(false);

        SetLastEvent("Product arrived and production count increased", "ProductArrived");
    }

    private async Task PulseProductArrivedAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", false).ConfigureAwait(false);
    }

    private async Task StartVisionCycleAsync(
        Dictionary<string, Tag> tags,
        SimulatorOptions currentOptions)
    {
        if (visionPhase != VisionHandshakePhase.Idle)
            return;

        if (DateTime.UtcNow - lastVisionTriggerAt < TimeSpan.FromMilliseconds(currentOptions.VisionIntervalMs))
            return;

        pendingVisionStatus = PickInspectionStatus(currentOptions);
        pendingVisionDefect = pendingVisionStatus == InspectionStatus.Fail ? PickDefectType() : null;
        pendingVisionTriggerId = $"TRG-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{productSequence:0000}";
        pendingProductSn = $"{currentWorkOrderNo}-{productSequence:000000}";
        lock (syncRoot)
        {
            wipProducts.Add(new WipProductState(
                pendingProductSn,
                currentWorkOrderNo,
                "ST02_VISION",
                "Processing",
                string.Empty,
                DateTime.UtcNow));

            if (wipProducts.Count > 30)
                wipProducts.RemoveRange(0, wipProducts.Count - 30);
        }

        visionPhase = VisionHandshakePhase.TriggerRaised;
        visionPhaseStartedAt = DateTime.UtcNow;
        visionBusyAt = DateTime.UtcNow.AddMilliseconds(150);
        visionCompleteAt = DateTime.UtcNow.AddMilliseconds(GetVisionCycleTimeMs());
        visionClearAt = null;
        lastVisionTriggerAt = DateTime.UtcNow;

        await WriteIfChangedAsync(tags, "Vision.TriggerId", pendingVisionTriggerId).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.ProductSn", pendingProductSn).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Trigger", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Done", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Result", "PENDING").ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.NgCode", string.Empty).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Error", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.ErrorCode", string.Empty).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Timeout", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.ResultTriggerId", string.Empty).ConfigureAwait(false);
        SetLastEvent("Vision trigger raised for arrived product", "VisionTriggered");
    }

    private async Task AdvanceVisionHandshakeAsync(
        Dictionary<string, Tag> tags,
        SimulatorOptions currentOptions,
        CancellationToken cancellationToken)
    {
        if (visionPhase == VisionHandshakePhase.Idle)
            return;

        var now = DateTime.UtcNow;
        if (visionPhaseStartedAt.HasValue &&
            now - visionPhaseStartedAt.Value > TimeSpan.FromSeconds(5) &&
            visionPhase != VisionHandshakePhase.Done)
        {
            await WriteIfChangedAsync(tags, "Vision.Timeout", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.Error", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.ErrorCode", "VISION_TIMEOUT").ConfigureAwait(false);
            SetLastEvent("Vision handshake timeout", "VisionTimeout");
            ResetVisionHandshake();
            return;
        }

        if (visionPhase == VisionHandshakePhase.TriggerRaised &&
            visionBusyAt.HasValue &&
            now >= visionBusyAt.Value)
        {
            await WriteIfChangedAsync(tags, "Vision.Busy", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.Trigger", false).ConfigureAwait(false);
            visionPhase = VisionHandshakePhase.Busy;
            SetLastEvent("Vision busy acknowledged, trigger lowered", "VisionBusyAck");
        }

        if (visionPhase == VisionHandshakePhase.Busy &&
            visionCompleteAt.HasValue &&
            now >= visionCompleteAt.Value)
        {
            await CompleteVisionResultAsync(tags, cancellationToken).ConfigureAwait(false);
            visionPhase = VisionHandshakePhase.Done;
            visionClearAt = DateTime.UtcNow.AddMilliseconds(Math.Max(400, currentOptions.TickIntervalMs));
        }

        if (visionPhase == VisionHandshakePhase.Done &&
            visionClearAt.HasValue &&
            now >= visionClearAt.Value)
        {
            await WriteIfChangedAsync(tags, "Vision.Done", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.Result", "IDLE").ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.NgCode", string.Empty).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.TriggerId", string.Empty).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.ProductSn", string.Empty).ConfigureAwait(false);
            ResetVisionHandshake();
            SetLastEvent("Vision done cleared by simulated PLC", "VisionDoneCleared");
        }
    }

    private async Task CompleteVisionResultAsync(
        Dictionary<string, Tag> tags,
        CancellationToken cancellationToken)
    {
        var result = await visionSimulator
            .GenerateInspectionResultAsync(pendingVisionStatus, pendingVisionDefect)
            .ConfigureAwait(false);

        if (result.IsFailure)
        {
            await WriteIfChangedAsync(tags, "Vision.Error", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Vision.ErrorCode", result.Error ?? "VISION_RESULT_FAILED").ConfigureAwait(false);
            SetLastEvent(result.Error ?? "Vision result generation failed", "VisionFailed");
            ResetVisionHandshake();
            return;
        }

        var resultText = pendingVisionStatus == InspectionStatus.Pass ? "OK" : "NG";
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Done", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Result", resultText).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.NgCode", pendingVisionDefect ?? string.Empty).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.ResultTriggerId", pendingVisionTriggerId).ConfigureAwait(false);

        var latest = await visionSimulator.GetLatestResultAsync().ConfigureAwait(false);
        if (latest is not null)
            await inspectionResultWorkflow.HandleInspectionResultAsync(latest, cancellationToken).ConfigureAwait(false);

        lock (syncRoot)
        {
            inspectionCount++;
            if (pendingVisionStatus == InspectionStatus.Pass)
                okCount++;
            else
                ngCount++;
        }

        if (pendingVisionStatus == InspectionStatus.Fail)
        {
            UpdateWipProduct(pendingProductSn, "ST03_NG_EJECT", "NgEjecting", "NG", null);
            await StartNgEjectAsync(tags).ConfigureAwait(false);
        }
        else
        {
            UpdateWipProduct(pendingProductSn, "ST03_UNLOAD", "Completed", "OK", DateTime.UtcNow);
        }

        SetLastEvent($"Vision inspection completed: {resultText}", pendingVisionStatus == InspectionStatus.Pass ? "VisionOk" : "VisionNg");
    }

    private async Task StartNgEjectAsync(Dictionary<string, Tag> tags)
    {
        if (ejectorPhase != EjectorPhase.Idle)
            return;

        ejectorPhase = EjectorPhase.Actuating;
        ejectorStartedAt = DateTime.UtcNow;
        ejectorCompleteAt = DateTime.UtcNow.AddMilliseconds(random.Next(1000, 3000));
        ejectorClearAt = null;
        ejectingProductSn = pendingProductSn;

        await WriteIfChangedAsync(tags, "Line.Blocked", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.BlockedReason", "NG_EJECT").ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Actuate", true).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Home", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Ejector.Done", false).ConfigureAwait(false);
        SetLastEvent("NG ejector actuated, line blocked", "NgEjectStarted");
    }

    private async Task ProcessEjectorAsync(Dictionary<string, Tag> tags)
    {
        if (ejectorPhase == EjectorPhase.Idle &&
            ReadBool(tags, "Line.Blocked") &&
            ReadBool(tags, "Ejector.Actuate"))
        {
            ejectorPhase = EjectorPhase.Actuating;
            ejectorStartedAt = DateTime.UtcNow;
            ejectorCompleteAt = DateTime.UtcNow.AddMilliseconds(random.Next(1000, 3000));
            ejectorClearAt = null;
            ejectingProductSn = pendingProductSn;
        }

        if (ejectorPhase == EjectorPhase.Idle)
            return;

        var now = DateTime.UtcNow;
        if (ejectorPhase == EjectorPhase.Actuating &&
            ejectorCompleteAt.HasValue &&
            now >= ejectorCompleteAt.Value)
        {
            var currentNgBin = ReadInt32(tags.GetValueOrDefault("NgBin.Count")?.CurrentValue.Value);
            await WriteIfChangedAsync(tags, "NgBin.Count", currentNgBin + 1).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Ejector.Actuate", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Ejector.Home", true).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Ejector.Done", true).ConfigureAwait(false);
            ejectorPhase = EjectorPhase.Returning;
            ejectorClearAt = now.AddMilliseconds(500);
            SetLastEvent("NG product ejected, ejector home confirmed", "NgEjectDone");
        }

        if (ejectorPhase == EjectorPhase.Returning &&
            ejectorClearAt.HasValue &&
            now >= ejectorClearAt.Value)
        {
            await WriteIfChangedAsync(tags, "Ejector.Done", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Line.Blocked", false).ConfigureAwait(false);
            await WriteIfChangedAsync(tags, "Line.BlockedReason", string.Empty).ConfigureAwait(false);
            UpdateWipProduct(ejectingProductSn, "ST03_NG_BIN", "Completed", "NG", DateTime.UtcNow);
            ResetEjectorState();
            SetLastEvent("Line unblocked after NG eject", "NgEjectCleared");
        }
    }

    private async Task WriteStoppedSignalsAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Line.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Trigger", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        SetLastEvent("Line idle, process data paused", "LineIdle");
    }

    private async Task WriteFaultedSignalsAsync(Dictionary<string, Tag> tags)
    {
        await WriteIfChangedAsync(tags, "Machine.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Trigger", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        SetLastEvent("Line faulted, production stopped", "LineFaulted");
    }

    private async Task WriteRunningSignalsAsync(
        Dictionary<string, Tag> tags,
        double baseSpeed,
        double basePressure,
        double baseTemperature,
        SimulatorOptions currentOptions)
    {
        var speed = Math.Round(baseSpeed + NextDouble(-0.04, 0.04), 2);
        var pressure = await IsPressureHighActiveAsync(tags).ConfigureAwait(false)
            ? 0.85
            : Math.Round(basePressure + NextDouble(-0.03, 0.03), 2);
        var temperature = Math.Round(baseTemperature + NextDouble(-0.8, 0.8), 1);

        await WriteAnalogIfSignificantAsync(tags, "Line.Speed", speed, currentOptions).ConfigureAwait(false);
        await WriteAnalogIfSignificantAsync(tags, "Conveyor01.Speed", speed, currentOptions).ConfigureAwait(false);
        await WriteAnalogIfSignificantAsync(tags, "Process.Pressure", pressure, currentOptions).ConfigureAwait(false);
        await WriteAnalogIfSignificantAsync(tags, "Pressure.Value", pressure, currentOptions).ConfigureAwait(false);
        await WriteAnalogIfSignificantAsync(tags, "Process.Temperature", temperature, currentOptions).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", true).ConfigureAwait(false);
        await UpdateSyntheticLoadTagsAsync(tags, currentOptions).ConfigureAwait(false);
    }

    private async Task UpdateSyntheticLoadTagsAsync(
        Dictionary<string, Tag> tags,
        SimulatorOptions currentOptions)
    {
        foreach (var tag in tags.Values
                     .Where(x => x.Name.StartsWith("Process.LoadAnalog", StringComparison.OrdinalIgnoreCase))
                     .ToArray())
        {
            if (NextDouble(0, 1) > currentOptions.AnalogChangeRate)
                continue;

            var value = Math.Round(ToDouble(tag.CurrentValue.Value) + NextDouble(-0.2, 0.2), 2);
            await WriteAnalogIfSignificantAsync(tags, tag.Name, value, currentOptions).ConfigureAwait(false);
        }

        foreach (var tag in tags.Values
                     .Where(x => x.Name.StartsWith("Process.LoadSwitch", StringComparison.OrdinalIgnoreCase))
                     .ToArray())
        {
            if (NextDouble(0, 1) > currentOptions.AnalogChangeRate / 10)
                continue;

            await WriteIfChangedAsync(tags, tag.Name, !ReadBool(tags, tag.Name)).ConfigureAwait(false);
        }
    }

    private async Task HandlePlcDisconnectedAsync(Dictionary<string, Tag> tags)
    {
        SetLineState(SimulatorLineState.Faulted);
        await WriteIfChangedAsync(tags, "Machine.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Line.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Speed", 0.0).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Conveyor01.Running", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Photoeye.ProductPresent", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Trigger", false).ConfigureAwait(false);
        await WriteIfChangedAsync(tags, "Vision.Busy", false).ConfigureAwait(false);
        await plcSimulator.WriteMultipleTagQualitiesAsync(CriticalPlcTags, TagQuality.Bad).ConfigureAwait(false);
        SetLastEvent("PLC disconnected, process data and production count paused", "PlcDisconnected");
    }

    private async Task RestoreCriticalTagQualityAsync() =>
        await plcSimulator.WriteMultipleTagQualitiesAsync(CriticalPlcTags, TagQuality.Good).ConfigureAwait(false);

    private async Task WriteAnalogIfSignificantAsync(
        Dictionary<string, Tag> tags,
        string tagName,
        double value,
        SimulatorOptions currentOptions)
    {
        if (currentOptions.DeadbandEnabled &&
            tags.TryGetValue(tagName, out var tag) &&
            Math.Abs(ToDouble(tag.CurrentValue.Value) - value) < currentOptions.AnalogDeadband)
        {
            return;
        }

        await WriteIfChangedAsync(tags, tagName, value).ConfigureAwait(false);
    }

    private async Task WriteIfChangedAsync(
        Dictionary<string, Tag> tags,
        string tagName,
        object value)
    {
        if (!tags.TryGetValue(tagName, out var tag))
            return;

        if (Equals(tag.CurrentValue.Value, value) && tag.Quality == TagQuality.Good)
            return;

        await plcSimulator.WriteTagValueAsync(tagName, value).ConfigureAwait(false);
        tags[tagName] = await plcSimulator.GetTagAsync(tag.Id).ConfigureAwait(false) ?? tag;

        lock (syncRoot)
            changedTagsInCurrentSecond++;
    }

    private async Task RefreshContextMetricsAsync(CancellationToken cancellationToken)
    {
        var workOrder = await productionContext.GetCurrentWorkOrderAsync(cancellationToken).ConfigureAwait(false);
        var production = await productionContext.GetCurrentProductionResultAsync(cancellationToken).ConfigureAwait(false);
        var activeAlarms = await alarmQueryService.GetActiveAlarmsAsync().ConfigureAwait(false);
        var mesSnapshot = mesQueueDiagnostics is null
            ? null
            : await mesQueueDiagnostics.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var historianSnapshot = historianQueueDiagnostics is null
            ? null
            : await historianQueueDiagnostics.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

        lock (syncRoot)
        {
            currentWorkOrderNo = workOrder?.WorkOrderNo ?? "-";
            okCount = Math.Max(okCount, production.PassQuantity);
            ngCount = Math.Max(ngCount, production.FailQuantity);
            activeAlarmCount = activeAlarms.Count;
            mesQueueDepth = mesSnapshot?.PendingCount ?? 0;
            historianQueueDepth = historianSnapshot?.BufferedCount ?? 0;
            droppedHistoryCount = historianSnapshot?.DroppedCount ?? 0;
        }
    }

    private Task UpdateChangedRateWindowAsync()
    {
        lock (syncRoot)
        {
            if (DateTime.UtcNow - lastChangedRateWindowAt < TimeSpan.FromSeconds(1))
                return Task.CompletedTask;

            changedTagCountPerSecond = changedTagsInCurrentSecond;
            changedTagsInCurrentSecond = 0;
            lastChangedRateWindowAt = DateTime.UtcNow;
        }

        return Task.CompletedTask;
    }

    private async Task<bool> IsPlcConnectedAsync()
    {
        var device = await plcSimulator.GetDeviceAsync(new DeviceId("PLC-001")).ConfigureAwait(false);
        return device?.ConnectionStatus == DeviceConnectionStatus.Connected;
    }

    private Task<bool> IsPressureHighActiveAsync(Dictionary<string, Tag> tags) =>
        Task.FromResult(ToDouble(tags.GetValueOrDefault("Pressure.Value")?.CurrentValue.Value) >= 0.8);

    private bool ShouldInjectCommunicationQualityFault(SimulatorOptions currentOptions) =>
        currentOptions.CommunicationFaultRate > 0 &&
        NextDouble(0, 1) < currentOptions.CommunicationFaultRate;

    private TimeSpan GetProductionInterval(SimulatorOptions currentOptions)
    {
        var jitter = currentOptions.CycleJitterMs == 0
            ? 0
            : random.Next(-currentOptions.CycleJitterMs, currentOptions.CycleJitterMs + 1);
        return TimeSpan.FromMilliseconds(Math.Max(
            currentOptions.TickIntervalMs,
            currentOptions.ProductionIntervalMs + jitter));
    }

    private int GetVisionCycleTimeMs() =>
        random.Next(250, 650);

    private InspectionStatus PickInspectionStatus(SimulatorOptions currentOptions)
    {
        if (currentOptions.AlarmBurstEnabled && tickCount % 3 == 0)
            return InspectionStatus.Fail;

        return NextDouble(0, 1) <= currentOptions.OkRate
            ? InspectionStatus.Pass
            : InspectionStatus.Fail;
    }

    private SimulatorOptions GetOptions()
    {
        lock (syncRoot)
            return options;
    }

    private void SetLineState(SimulatorLineState nextState)
    {
        lock (syncRoot)
        {
            if (lineState == nextState)
                return;

            lineState = nextState;
            stateChangedAt = DateTime.UtcNow;
        }
    }

    private void SetLastEvent(string message, string scenario)
    {
        lock (syncRoot)
        {
            lastEvent = message;
            lastScenario = scenario;
        }
    }

    private void ResetVisionHandshake()
    {
        visionBusyAt = null;
        visionCompleteAt = null;
        visionClearAt = null;
        pendingVisionDefect = null;
        pendingVisionStatus = InspectionStatus.Pass;
        pendingVisionTriggerId = string.Empty;
        pendingProductSn = string.Empty;
        visionPhase = VisionHandshakePhase.Idle;
        visionPhaseStartedAt = null;
    }

    private void ResetEjectorState()
    {
        ejectorCompleteAt = null;
        ejectorClearAt = null;
        ejectorStartedAt = null;
        ejectorPhase = EjectorPhase.Idle;
        ejectingProductSn = string.Empty;
    }

    private VisionHandshakeSnapshot CreateVisionSnapshot()
    {
        var elapsed = visionPhaseStartedAt.HasValue
            ? (DateTime.UtcNow - visionPhaseStartedAt.Value).TotalMilliseconds
            : 0;

        return new VisionHandshakeSnapshot
        {
            TriggerId = string.IsNullOrWhiteSpace(pendingVisionTriggerId) ? "-" : pendingVisionTriggerId,
            ProductSn = string.IsNullOrWhiteSpace(pendingProductSn) ? "-" : pendingProductSn,
            Phase = visionPhase.ToString(),
            ElapsedMs = Math.Round(elapsed, 0),
            Timeout = elapsed > 5000 && visionPhase != VisionHandshakePhase.Idle,
            ErrorCode = elapsed > 5000 && visionPhase != VisionHandshakePhase.Idle ? "VISION_TIMEOUT" : string.Empty,
            Trigger = visionPhase == VisionHandshakePhase.TriggerRaised,
            Busy = visionPhase == VisionHandshakePhase.Busy,
            Done = visionPhase == VisionHandshakePhase.Done,
            Result = visionPhase == VisionHandshakePhase.Done
                ? pendingVisionStatus == InspectionStatus.Pass ? "OK" : "NG"
                : visionPhase == VisionHandshakePhase.Idle ? "-" : "PENDING",
            ResultTriggerId = visionPhase == VisionHandshakePhase.Done ? pendingVisionTriggerId : "-"
        };
    }

    private EjectorSnapshot CreateEjectorSnapshot()
    {
        var elapsed = ejectorStartedAt.HasValue
            ? (DateTime.UtcNow - ejectorStartedAt.Value).TotalMilliseconds
            : 0;

        return new EjectorSnapshot
        {
            Actuate = ejectorPhase == EjectorPhase.Actuating,
            Home = ejectorPhase != EjectorPhase.Actuating,
            Done = ejectorPhase == EjectorPhase.Returning,
            LineBlocked = ejectorPhase != EjectorPhase.Idle,
            BlockedReason = ejectorPhase == EjectorPhase.Idle ? string.Empty : "NG_EJECT",
            Phase = ejectorPhase.ToString(),
            BlockedDurationMs = Math.Round(elapsed, 0)
        };
    }

    private void UpdateWipProduct(
        string productSn,
        string station,
        string status,
        string lastResult,
        DateTime? leftAt)
    {
        if (string.IsNullOrWhiteSpace(productSn))
            return;

        lock (syncRoot)
        {
            var product = wipProducts.LastOrDefault(x =>
                x.ProductSn.Equals(productSn, StringComparison.OrdinalIgnoreCase));
            product?.Update(station, status, lastResult, leftAt);
        }
    }

    private double NextDouble(double min, double max) =>
        min + random.NextDouble() * (max - min);

    private static bool ReadBool(Dictionary<string, Tag> tags, string tagName)
    {
        if (!tags.TryGetValue(tagName, out var tag))
            return false;

        return tag.CurrentValue.Value switch
        {
            bool boolean => boolean,
            string text when bool.TryParse(text, out var parsed) => parsed,
            int integer => integer != 0,
            _ => false
        };
    }

    private static bool ReadLegacyCommandRequest(Dictionary<string, Tag> tags, string commandName) =>
        commandName switch
        {
            "Start" => ReadBool(tags, "Machine.StartCommand"),
            "Stop" => ReadBool(tags, "Machine.StopCommand"),
            _ => false
        };

    private async Task WriteLegacyCommandRequestAsync(Dictionary<string, Tag> tags, string commandName, bool value)
    {
        switch (commandName)
        {
            case "Start":
                await WriteIfChangedAsync(tags, "Machine.StartCommand", value).ConfigureAwait(false);
                break;
            case "Stop":
                await WriteIfChangedAsync(tags, "Machine.StopCommand", value).ConfigureAwait(false);
                break;
        }
    }

    private static string ReadString(Dictionary<string, Tag> tags, string tagName)
    {
        if (!tags.TryGetValue(tagName, out var tag))
            return string.Empty;

        return tag.CurrentValue.Value?.ToString() ?? string.Empty;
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

    private static double ToDouble(object? value)
    {
        return value switch
        {
            double d => d,
            float f => f,
            int i => i,
            long l => l,
            string s when double.TryParse(s, out var parsed) => parsed,
            _ => 0
        };
    }

    private static string PickDefectType()
    {
        var defects = new[] { "Scratch", "MissingPart", "DimensionOutOfTolerance", "DirtyLensFalseNg" };
        return defects[Random.Shared.Next(defects.Length)];
    }

    private enum SimulatorLineState
    {
        Idle,
        Starting,
        Running,
        Starved,
        Blocked,
        Faulted,
        Stopping
    }

    private enum CommandHandshakePhase
    {
        Idle,
        Acknowledging,
        Executing,
        Completed,
        Error
    }

    private enum VisionHandshakePhase
    {
        Idle,
        TriggerRaised,
        Busy,
        Done
    }

    private enum EjectorPhase
    {
        Idle,
        Actuating,
        Returning
    }

    private sealed class CommandHandshakeState
    {
        public string Name { get; }
        public CommandHandshakePhase Phase { get; private set; } = CommandHandshakePhase.Idle;
        public DateTime StartedAt { get; private set; }
        public DateTime AckAt { get; private set; }
        public DateTime DoneAt { get; private set; }
        public DateTime? ClearAt { get; private set; }
        public string ErrorCode { get; private set; } = string.Empty;
        public bool Timeout => ErrorCode == "COMMAND_TIMEOUT";

        public CommandHandshakeState(string name)
        {
            Name = name;
        }

        public void Begin(DateTime now)
        {
            StartedAt = now;
            AckAt = now.AddMilliseconds(200);
            DoneAt = now.AddMilliseconds(Name == "Start" ? 900 : 600);
            ClearAt = null;
            ErrorCode = string.Empty;
            Phase = CommandHandshakePhase.Acknowledging;
        }

        public void MarkExecuting(DateTime now)
        {
            Phase = CommandHandshakePhase.Executing;
            if (DoneAt < now)
                DoneAt = now.AddMilliseconds(200);
        }

        public void Complete(DateTime now)
        {
            Phase = CommandHandshakePhase.Completed;
            ClearAt = now.AddSeconds(1);
        }

        public void Fail(string errorCode, DateTime now)
        {
            ErrorCode = errorCode;
            Phase = CommandHandshakePhase.Error;
            ClearAt = now.AddSeconds(2);
        }

        public void Reset()
        {
            Phase = CommandHandshakePhase.Idle;
            StartedAt = default;
            AckAt = default;
            DoneAt = default;
            ClearAt = null;
            ErrorCode = string.Empty;
        }

        public CommandHandshakeSnapshot ToSnapshot()
        {
            var elapsed = StartedAt == default
                ? 0
                : (DateTime.UtcNow - StartedAt).TotalMilliseconds;

            return new CommandHandshakeSnapshot
            {
                Name = Name,
                Request = Phase is CommandHandshakePhase.Acknowledging or CommandHandshakePhase.Executing,
                Ack = Phase is CommandHandshakePhase.Executing or CommandHandshakePhase.Completed,
                Done = Phase == CommandHandshakePhase.Completed,
                Error = Phase == CommandHandshakePhase.Error,
                ErrorCode = ErrorCode,
                Phase = Phase.ToString(),
                ElapsedMs = Math.Round(elapsed, 0),
                Timeout = Timeout
            };
        }
    }

    private sealed class WipProductState
    {
        public string ProductSn { get; }
        public string WorkOrderNo { get; }
        public string Station { get; private set; }
        public string Status { get; private set; }
        public string LastResult { get; private set; }
        public DateTime ArrivedAt { get; }
        public DateTime? LeftAt { get; private set; }

        public WipProductState(
            string productSn,
            string workOrderNo,
            string station,
            string status,
            string lastResult,
            DateTime arrivedAt)
        {
            ProductSn = productSn;
            WorkOrderNo = workOrderNo;
            Station = station;
            Status = status;
            LastResult = lastResult;
            ArrivedAt = arrivedAt;
        }

        public void Update(
            string station,
            string status,
            string lastResult,
            DateTime? leftAt)
        {
            Station = station;
            Status = status;
            LastResult = lastResult;
            LeftAt = leftAt;
        }

        public WipProductSnapshot ToSnapshot() => new()
        {
            ProductSn = ProductSn,
            WorkOrderNo = WorkOrderNo,
            Station = Station,
            Status = Status,
            LastResult = LastResult,
            ArrivedAt = ArrivedAt,
            LeftAt = LeftAt
        };
    }
}
