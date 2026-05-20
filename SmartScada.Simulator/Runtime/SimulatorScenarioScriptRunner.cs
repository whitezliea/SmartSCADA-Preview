using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;
using SmartScada.Domain.Mes;
using SmartScada.Domain.Tags;
using SmartScada.Domain.Vision;
using SmartScada.Simulator.MesSimulator;
using SmartScada.Simulator.PlcSimulator;

namespace SmartScada.Simulator.Runtime;

public sealed class SimulatorScenarioScriptRunner : ISimulatorScenarioScriptRunner
{
    private const string ScenarioName = "Ten products, fifth product fixed NG";
    private const string WorkOrderNo = "WO-SCENARIO-010";
    private const string ProductCode = "Product-A";
    private const string RecipeName = "Recipe-A";

    private readonly PlcSimulatorService plcSimulator;
    private readonly MesSimulatorService mesSimulator;
    private readonly IProductionContextService productionContext;
    private readonly IInspectionResultWorkflowService inspectionResultWorkflow;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly IAlarmCommandService alarmCommandService;
    private readonly IMesUploadTaskRepository mesUploadTaskRepository;

    public SimulatorScenarioScriptRunner(
        PlcSimulatorService plcSimulator,
        MesSimulatorService mesSimulator,
        IProductionContextService productionContext,
        IInspectionResultWorkflowService inspectionResultWorkflow,
        IAlarmQueryService alarmQueryService,
        IAlarmCommandService alarmCommandService,
        IMesUploadTaskRepository mesUploadTaskRepository)
    {
        this.plcSimulator = plcSimulator;
        this.mesSimulator = mesSimulator;
        this.productionContext = productionContext;
        this.inspectionResultWorkflow = inspectionResultWorkflow;
        this.alarmQueryService = alarmQueryService;
        this.alarmCommandService = alarmCommandService;
        this.mesUploadTaskRepository = mesUploadTaskRepository;
    }

    public async Task<Result<SimulatorScenarioResult>> RunTenProductsFifthNgAsync(
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTime.UtcNow;
        var scenarioRunId = startedAt.ToString("yyyyMMddHHmmssfff");
        await PrepareScenarioAsync(cancellationToken).ConfigureAwait(false);

        var alarmCountBefore = await CountVisionNgAlarmsAsync().ConfigureAwait(false);
        var traces = new List<SimulatorScenarioProductTrace>();
        var heartbeatTrace = new List<int>();
        var lineBlockedObserved = false;
        var fifthProductEjectorActuated = false;

        for (var sequence = 1; sequence <= 10; sequence++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var isNg = sequence == 5;
            var productSn = $"{WorkOrderNo}-{scenarioRunId}-SN{sequence:000}";
            var triggerId = $"{WorkOrderNo}-{scenarioRunId}-TRG{sequence:000}";
            var resultId = $"SCN-REAL-LINE-{scenarioRunId}-{sequence:000}";
            var resultText = isNg ? "NG" : "OK";

            await SimulateProductArrivedAsync(sequence, productSn, triggerId).ConfigureAwait(false);

            var result = new InspectionResult(
                resultId,
                RecipeName,
                isNg ? InspectionStatus.Fail : InspectionStatus.Pass,
                DateTime.UtcNow,
                isNg
                    ? new[] { new DefectInfo("Scratch", "Scenario fixed NG", "ST02_VISION", 0.95) }
                    : Array.Empty<DefectInfo>(),
                isNg ? 3650 : 3180);

            await CompleteVisionHandshakeAsync(triggerId, resultText, isNg).ConfigureAwait(false);

            var ejectorActuated = false;
            var lineBlocked = false;
            if (isNg)
            {
                (ejectorActuated, lineBlocked) = await SimulateNgEjectAsync().ConfigureAwait(false);
                fifthProductEjectorActuated = ejectorActuated;
                lineBlockedObserved |= lineBlocked;
            }

            var workflowResult = await inspectionResultWorkflow
                .HandleInspectionResultAsync(result, cancellationToken)
                .ConfigureAwait(false);
            if (workflowResult.IsFailure)
                return Result<SimulatorScenarioResult>.Failure(workflowResult.Error ?? "Inspection workflow failed.");

            await ClearVisionHandshakeAsync().ConfigureAwait(false);

            heartbeatTrace.Add(ReadInt32(await ReadTagValueAsync("PLC.Heartbeat").ConfigureAwait(false)));
            traces.Add(new SimulatorScenarioProductTrace
            {
                Sequence = sequence,
                ProductSn = productSn,
                TriggerId = triggerId,
                ResultTriggerId = triggerId,
                Result = resultText,
                EjectorActuated = ejectorActuated,
                LineBlocked = lineBlocked
            });
        }

        var productionCount = ReadInt32(await ReadTagValueAsync("Production.Count").ConfigureAwait(false));
        var production = await productionContext.GetCurrentProductionResultAsync(cancellationToken).ConfigureAwait(false);
        var alarmCountAfter = await CountVisionNgAlarmsAsync().ConfigureAwait(false);
        var mesVisionTaskCount = await WaitForMesVisionUploadTasksAsync(
                scenarioRunId,
                expectedCount: 10,
                cancellationToken)
            .ConfigureAwait(false);

        var visionNgAlarmCount = alarmCountAfter - alarmCountBefore;
        var triggerIdMatched = traces.All(x => string.Equals(x.TriggerId, x.ResultTriggerId, StringComparison.OrdinalIgnoreCase));
        var heartbeatIncreasing = IsStrictlyIncrementingByOne(heartbeatTrace);

        var checks = new[]
        {
            Check("Production.Count", "10", productionCount.ToString(), productionCount == 10),
            Check("OK count", "9", production.PassQuantity.ToString(), production.PassQuantity == 9),
            Check("NG count", "1", production.FailQuantity.ToString(), production.FailQuantity == 1),
            Check("ALM-VISION-NG raised once", "1", visionNgAlarmCount.ToString(), visionNgAlarmCount == 1),
            Check("MES VisionResult upload tasks", ">= 10", mesVisionTaskCount.ToString(), mesVisionTaskCount >= 10),
            Check("Fifth product ejector actuated", "true", fifthProductEjectorActuated.ToString(), fifthProductEjectorActuated),
            Check("Line.Blocked observed", "true", lineBlockedObserved.ToString(), lineBlockedObserved),
            Check("Heartbeat strictly increments", "1..10", string.Join(",", heartbeatTrace), heartbeatIncreasing),
            Check("Vision TriggerId matched ResultTriggerId", "true", triggerIdMatched.ToString(), triggerIdMatched)
        };

        return Result<SimulatorScenarioResult>.Success(new SimulatorScenarioResult
        {
            ScenarioName = ScenarioName,
            StartedAt = startedAt,
            FinishedAt = DateTime.UtcNow,
            ProductionCount = productionCount,
            OkCount = production.PassQuantity,
            NgCount = production.FailQuantity,
            VisionNgAlarmCount = visionNgAlarmCount,
            MesVisionUploadTaskCount = mesVisionTaskCount,
            FifthProductEjectorActuated = fifthProductEjectorActuated,
            LineBlockedObserved = lineBlockedObserved,
            HeartbeatStrictlyIncreasing = heartbeatIncreasing,
            TriggerIdMatched = triggerIdMatched,
            HeartbeatTrace = heartbeatTrace.ToArray(),
            ProductTraces = traces.ToArray(),
            Checks = checks
        });
    }

    private async Task PrepareScenarioAsync(CancellationToken cancellationToken)
    {
        await productionContext.ResetAsync(cancellationToken).ConfigureAwait(false);
        await ClearActiveVisionNgAlarmAsync().ConfigureAwait(false);

        mesSimulator.DisableUploadFailureMode();
        var workOrder = new WorkOrder(WorkOrderNo, ProductCode, RecipeName, 10);
        workOrder.Start();
        await productionContext.SetCurrentWorkOrderAsync(workOrder, cancellationToken).ConfigureAwait(false);

        await plcSimulator.WriteMultipleTagsAsync(new Dictionary<string, object>
        {
            ["PLC.Heartbeat"] = 0,
            ["Production.Count"] = 0,
            ["Machine.Running"] = true,
            ["Machine.AutoMode"] = true,
            ["Machine.ReadyToStart"] = true,
            ["Machine.StartRejectReason"] = string.Empty,
            ["Line.Speed"] = 1.2,
            ["Line.Blocked"] = false,
            ["Line.BlockedReason"] = string.Empty,
            ["Line.Starved"] = false,
            ["Conveyor01.Running"] = true,
            ["Conveyor01.Fault"] = false,
            ["Vision01.Running"] = true,
            ["Vision.Trigger"] = false,
            ["Vision.TriggerId"] = string.Empty,
            ["Vision.ProductSn"] = string.Empty,
            ["Vision.Busy"] = false,
            ["Vision.Done"] = false,
            ["Vision.Result"] = "IDLE",
            ["Vision.NgCode"] = string.Empty,
            ["Vision.ResultTriggerId"] = string.Empty,
            ["Ejector.Actuate"] = false,
            ["Ejector.Home"] = true,
            ["Ejector.Done"] = false,
            ["Ejector.Fault"] = false,
            ["NgBin.Count"] = 0,
            ["NgBin.Full"] = false,
            ["Mes.Online"] = true,
            ["Mes.WorkOrder"] = WorkOrderNo,
            ["WorkOrder.Loaded"] = true,
            ["WorkOrder.No"] = WorkOrderNo,
            ["WorkOrder.ProductCode"] = ProductCode,
            ["Recipe.SelectedId"] = RecipeName,
            ["Recipe.ActiveId"] = RecipeName,
            ["Recipe.MatchResult"] = true
        }).ConfigureAwait(false);

        await plcSimulator.WriteMultipleTagQualitiesAsync(
                new[]
                {
                    "PLC.Heartbeat",
                    "Machine.Running",
                    "Line.Speed",
                    "Conveyor01.Running",
                    "Production.Count",
                    "Vision.Trigger",
                    "Vision.Busy",
                    "Vision.Done",
                    "Vision.Result"
                },
                TagQuality.Good)
            .ConfigureAwait(false);
    }

    private async Task SimulateProductArrivedAsync(int sequence, string productSn, string triggerId)
    {
        await plcSimulator.WriteTagValueAsync("PLC.Heartbeat", sequence).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Production.Count", sequence).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Photoeye.ProductPresent", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.TriggerId", triggerId).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.ProductSn", productSn).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Trigger", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Busy", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Done", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Result", "PENDING").ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.ResultTriggerId", string.Empty).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Busy", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Trigger", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Photoeye.ProductPresent", false).ConfigureAwait(false);
    }

    private async Task CompleteVisionHandshakeAsync(string triggerId, string resultText, bool isNg)
    {
        await plcSimulator.WriteTagValueAsync("Vision.Busy", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Done", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Result", resultText).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.NgCode", isNg ? "Scratch" : string.Empty).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.ResultTriggerId", triggerId).ConfigureAwait(false);
    }

    private async Task<(bool EjectorActuated, bool LineBlocked)> SimulateNgEjectAsync()
    {
        await plcSimulator.WriteTagValueAsync("Line.Blocked", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", "SCENARIO_NG_EJECT").ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Actuate", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Home", false).ConfigureAwait(false);

        var lineBlocked = ReadBool(await ReadTagValueAsync("Line.Blocked").ConfigureAwait(false));
        var ejectorActuated = ReadBool(await ReadTagValueAsync("Ejector.Actuate").ConfigureAwait(false));

        await plcSimulator.WriteTagValueAsync("NgBin.Count", 1).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Actuate", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Home", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Done", true).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Line.Blocked", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Line.BlockedReason", string.Empty).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Ejector.Done", false).ConfigureAwait(false);

        return (ejectorActuated, lineBlocked);
    }

    private async Task ClearVisionHandshakeAsync()
    {
        await plcSimulator.WriteTagValueAsync("Vision.Done", false).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.Result", "IDLE").ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.NgCode", string.Empty).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.TriggerId", string.Empty).ConfigureAwait(false);
        await plcSimulator.WriteTagValueAsync("Vision.ProductSn", string.Empty).ConfigureAwait(false);
    }

    private async Task ClearActiveVisionNgAlarmAsync()
    {
        var alarms = await alarmQueryService.GetActiveAlarmsAsync().ConfigureAwait(false);
        foreach (var alarm in alarms.Where(IsVisionNgAlarm))
            await alarmCommandService.ClearAlarmAsync(alarm.Id).ConfigureAwait(false);
    }

    private async Task<int> CountVisionNgAlarmsAsync()
    {
        var alarms = await alarmQueryService.GetAllAlarmsAsync().ConfigureAwait(false);
        return alarms.Count(IsVisionNgAlarm);
    }

    private async Task<int> CountMesVisionUploadTasksAsync(
        string scenarioRunId,
        CancellationToken cancellationToken)
    {
        var tasks = await mesUploadTaskRepository.GetRecentAsync(500, cancellationToken).ConfigureAwait(false);
        return tasks.Count(x =>
            x.TaskType.Equals("VisionResult", StringComparison.OrdinalIgnoreCase) &&
            x.BusinessKey.Contains(scenarioRunId, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<int> WaitForMesVisionUploadTasksAsync(
        string scenarioRunId,
        int expectedCount,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var count = await CountMesVisionUploadTasksAsync(scenarioRunId, cancellationToken).ConfigureAwait(false);
            if (count >= expectedCount)
                return count;

            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }

        return await CountMesVisionUploadTasksAsync(scenarioRunId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<object?> ReadTagValueAsync(string tagName)
    {
        var tags = await plcSimulator.GetAllTagsAsync().ConfigureAwait(false);
        return tags.FirstOrDefault(x => x.Name.Equals(tagName, StringComparison.OrdinalIgnoreCase))
            ?.CurrentValue.Value;
    }

    private static bool IsVisionNgAlarm(Alarm alarm) =>
        alarm.Id.Value.StartsWith("ALM-VISION-NG", StringComparison.OrdinalIgnoreCase);

    private static SimulatorScenarioCheck Check(
        string name,
        string expected,
        string actual,
        bool passed) =>
        new()
        {
            Name = name,
            Expected = expected,
            Actual = actual,
            Passed = passed
        };

    private static bool IsStrictlyIncrementingByOne(IReadOnlyList<int> values)
    {
        if (values.Count == 0)
            return false;

        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] != i + 1)
                return false;
        }

        return true;
    }

    private static bool ReadBool(object? value) =>
        value switch
        {
            bool boolean => boolean,
            int integer => integer != 0,
            string text when bool.TryParse(text, out var parsed) => parsed,
            _ => false
        };

    private static int ReadInt32(object? value) =>
        value switch
        {
            int integer => integer,
            long longValue => (int)longValue,
            double doubleValue => (int)doubleValue,
            string text when int.TryParse(text, out var parsed) => parsed,
            _ => 0
        };
}
