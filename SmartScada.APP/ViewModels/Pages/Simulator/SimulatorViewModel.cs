using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Common;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Tags;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;

namespace SmartScada.App.ViewModels.Pages.Simulator;

public partial class SimulatorViewModel : PageViewModelBase
{
    private readonly ISimulatorControlService simulatorControlService;
    private readonly ISimulatorRuntimeLoopService simulatorRuntimeLoopService;
    private readonly ISimulatorScenarioScriptRunner simulatorScenarioScriptRunner;
    private readonly ITagQueryService tagQueryService;
    private readonly DispatcherTimer refreshTimer;

    public override string PageKey => "Simulator";

    [ObservableProperty]
    private bool isSimulatorRunning;

    [ObservableProperty]
    private int simulationTickInterval;

    [ObservableProperty]
    private long simulationTickCount;

    [ObservableProperty]
    private string lastTickAtText = "-";

    [ObservableProperty]
    private string lineSimulationState = "Stopped";

    [ObservableProperty]
    private string loadProfileName = "Demo";

    [ObservableProperty]
    private string currentWorkOrderNo = "-";

    [ObservableProperty]
    private int totalTagCount;

    [ObservableProperty]
    private int changedTagCountPerSecond;

    [ObservableProperty]
    private int generatedProducts;

    [ObservableProperty]
    private int inspectionCount;

    [ObservableProperty]
    private int okCount;

    [ObservableProperty]
    private int ngCount;

    [ObservableProperty]
    private int activeAlarmCount;

    [ObservableProperty]
    private int mesQueueDepth;

    [ObservableProperty]
    private int historianQueueDepth;

    [ObservableProperty]
    private int droppedHistoryCount;

    [ObservableProperty]
    private string startCommandPhase = "Idle";

    [ObservableProperty]
    private string stopCommandPhase = "Idle";

    [ObservableProperty]
    private string resetCommandPhase = "Idle";

    [ObservableProperty]
    private string commandHandshakeSummary = "-";

    [ObservableProperty]
    private string visionHandshakeSummary = "-";

    [ObservableProperty]
    private string ejectorSummary = "-";

    [ObservableProperty]
    private string startConditionSummary = "-";

    [ObservableProperty]
    private string wipSummary = "-";

    [ObservableProperty]
    private bool isReadyToStart;

    [ObservableProperty]
    private string startRejectReason = string.Empty;

    [ObservableProperty]
    private string lastScenario = "-";

    [ObservableProperty]
    private SimulatorTagOption? selectedManualTag;

    [ObservableProperty]
    private string? selectedManualTagName;

    [ObservableProperty]
    private string manualTagValue = "0.85";

    [ObservableProperty]
    private string lastSimulationEvent = "Simulator ready";

    [ObservableProperty]
    private string scenarioValidationStatus = "Not run";

    [ObservableProperty]
    private string scenarioValidationSummary = "-";

    public ObservableCollection<SimulatorTagOption> ManualTags { get; } = new();
    public ObservableCollection<string> SimulationEventLogs { get; } = new();
    public ObservableCollection<ScenarioCheckItemViewModel> ScenarioChecks { get; } = new();
    public ObservableCollection<ScenarioProductTraceItemViewModel> ScenarioProductTraces { get; } = new();

    public bool CanStartSimulator => !IsSimulatorRunning;
    public bool CanStopSimulator => IsSimulatorRunning;
    public string SimulatorStatusText => IsSimulatorRunning ? "Running" : "Stopped";

    public SimulatorViewModel(
        ISimulatorControlService simulatorControlService,
        ISimulatorRuntimeLoopService simulatorRuntimeLoopService,
        ISimulatorScenarioScriptRunner simulatorScenarioScriptRunner,
        ITagQueryService tagQueryService,
        IAppRuntimeLogService logService)
    {
        this.simulatorControlService = simulatorControlService;
        this.simulatorRuntimeLoopService = simulatorRuntimeLoopService;
        this.simulatorScenarioScriptRunner = simulatorScenarioScriptRunner;
        this.tagQueryService = tagQueryService;

        InjectLog(logService);
        Title = "模拟器 Simulator";

        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        refreshTimer.Tick += async (_, _) => await RefreshRuntimeSnapshotAsync();
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        ScadaLogger.Debug("Simulator(模拟器) 页面初始化");
        await RefreshRuntimeSnapshotAsync();
        await LoadManualTagsAsync();
        AddEvent("Simulator page initialized");
        refreshTimer.Start();
    }

    public override async Task RefreshAsync()
    {
        ScadaLogger.Debug("Simulator: 刷新页面数据");
        await RefreshRuntimeSnapshotAsync();
        await LoadManualTagsAsync();
    }

    public override Task OnNavigatedFromAsync()
    {
        refreshTimer.Stop();
        return Task.CompletedTask;
    }

    partial void OnIsSimulatorRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanStartSimulator));
        OnPropertyChanged(nameof(CanStopSimulator));
        OnPropertyChanged(nameof(SimulatorStatusText));
    }

    partial void OnSelectedManualTagNameChanged(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        SelectedManualTag = ManualTags.FirstOrDefault(x =>
            x.Name.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    partial void OnSelectedManualTagChanged(SimulatorTagOption? value)
    {
        SelectedManualTagName = value?.Name;
        ManualTagValue = value?.CurrentValue ?? string.Empty;
    }

    [RelayCommand]
    private async Task StartSimulatorAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【启动自动模拟】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorRuntimeLoopService.StartAsync(),
            "启动自动模拟",
            "自动模拟已启动",
            refreshState: true);
    }

    [RelayCommand]
    private async Task StopSimulatorAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【暂停自动模拟】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorRuntimeLoopService.StopAsync(),
            "暂停自动模拟",
            "自动模拟已暂停",
            refreshState: true);
    }

    [RelayCommand]
    private async Task ResetSimulationAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【重置模拟数据】按钮");
        await simulatorRuntimeLoopService.StopAsync();
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.ResetSimulationAsync(),
            "重置模拟数据",
            "模拟数据已重置",
            refreshState: true);
        await simulatorRuntimeLoopService.ResetMetricsAsync();
        await RefreshRuntimeSnapshotAsync();
        LineSimulationState = "Idle";
    }

    [RelayCommand]
    private async Task StartLineSimulationAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【启动产线模拟】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.StartLineAsync(),
            "启动产线运行",
            "产线运行已启动");
        LineSimulationState = "Running";
    }

    [RelayCommand]
    private async Task StopLineSimulationAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【停止产线模拟】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.StopLineAsync(),
            "停止产线运行",
            "产线运行已停止");
        LineSimulationState = "Stopped";
    }

    [RelayCommand]
    private async Task IncreaseProductCountAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【产品计数+1】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.IncreaseProductCountAsync(),
            "产品计数 +1",
            "产品计数已手动增加");
    }

    [RelayCommand]
    private async Task GenerateVisionOkAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【生成视觉 OK】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.GenerateVisionOkAsync(),
            "生成视觉 OK",
            "已生成单步视觉 OK");
    }

    [RelayCommand]
    private async Task GenerateVisionNgAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【生成视觉 NG】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.GenerateVisionNgAsync(),
            "生成视觉 NG",
            "已触发视觉 NG");
    }

    [RelayCommand]
    private async Task TriggerPlcDisconnectAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【触发 PLC 断线】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.TriggerPlcDisconnectAsync(),
            "触发 PLC 断线",
            "PLC 已断线");
    }

    [RelayCommand]
    private async Task RecoverPlcConnectionAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【恢复 PLC 连接】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.RecoverPlcConnectionAsync(),
            "恢复 PLC 连接",
            "PLC 连接已恢复");
    }

    [RelayCommand]
    private async Task TriggerDeviceFaultAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【触发设备故障】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.TriggerDeviceFaultAsync(),
            "触发设备故障",
            "Conveyor01 故障已触发");
        LineSimulationState = "Fault";
    }

    [RelayCommand]
    private async Task RecoverDeviceFaultAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【恢复设备故障】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.RecoverDeviceFaultAsync(),
            "恢复设备故障",
            "Conveyor01 故障已恢复");
        LineSimulationState = "Idle";
    }

    [RelayCommand]
    private async Task TriggerPressureHighAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【触发压力过高】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.TriggerPressureHighAsync(),
            "触发压力过高",
            "压力过高已触发");
    }

    [RelayCommand]
    private async Task RecoverPressureAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【恢复压力】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.RecoverPressureAsync(),
            "恢复压力",
            "压力已恢复正常");
    }

    [RelayCommand]
    private async Task TriggerMesUploadFailureAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【触发 MES 故障】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.TriggerMesUploadFailureAsync(),
            "触发 MES 故障",
            "MES 故障模式已开启");
    }

    [RelayCommand]
    private async Task RecoverMesUploadAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【恢复 MES】按钮");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.RecoverMesUploadAsync(),
            "恢复 MES",
            "MES 故障模式已关闭");
    }

    [RelayCommand]
    private async Task WriteManualTagAsync()
    {
        if (SelectedManualTag is null)
        {
            SetError("请先选择要写入的 Tag。");
            return;
        }

        if (!TryConvertManualValue(SelectedManualTag.DataType, ManualTagValue, out var value, out var error))
        {
            SetError(error);
            AddEvent($"Failed: {error}");
            return;
        }

        ScadaLogger.Debug($"Simulator: 用户点击【手动写入 Tag】→ {SelectedManualTag.Name} = {ManualTagValue}");
        await ExecuteSimulationCommandAsync(
            () => simulatorControlService.WriteManualTagAsync(SelectedManualTag.Name, value),
            "手动写入 Tag",
            $"Tag written: {SelectedManualTag.Name} = {value}");
    }

    [RelayCommand]
    private async Task RunFullDemoScenarioAsync()
    {
        ScadaLogger.Debug("Simulator: 用户点击【运行一次演示脚本】按钮");
        await ExecuteSimulationCommandAsync(
            RunFullDemoWithRuntimeAsync,
            "运行一次演示脚本",
            "一次演示脚本已完成",
            refreshState: true);
        LineSimulationState = "Running -> NG -> Alarm -> Recovered";
    }

    [RelayCommand]
    private void ClearSimulationLogs()
    {
        ScadaLogger.Debug("Simulator: 用户点击【清除模拟日志】按钮");
        SimulationEventLogs.Clear();
        LastSimulationEvent = "Simulation logs cleared";
    }

    private async Task ExecuteSimulationCommandAsync(
        Func<Task<Result>> action,
        string busyMessage,
        string successMessage,
        bool refreshState = false)
    {
        await RunBusyAsync(async () =>
        {
            var result = await action();
            if (result.IsFailure)
            {
                SetError(result.Error ?? "模拟器命令执行失败。");
                AddEvent($"Failed: {result.Error}");
                return;
            }

            if (refreshState)
            {
                await RefreshRuntimeSnapshotAsync();
            }

            AddEvent(successMessage);
            Log.LogInfo(LogModule.System, successMessage);
            await LoadManualTagsAsync();
        }, busyMessage);
    }

    private async Task<Result> RunFullDemoWithRuntimeAsync()
    {
        var startResult = await simulatorRuntimeLoopService.StartAsync();
        if (startResult.IsFailure)
            return startResult;

        return await simulatorControlService.RunFullDemoScenarioAsync();
    }

    [RelayCommand]
    private async Task RunTenProductsFifthNgScenarioAsync()
    {
        await RunBusyAsync(async () =>
        {
            ScenarioValidationStatus = "Running";
            ScenarioValidationSummary = "Scenario is running...";
            ScenarioChecks.Clear();
            ScenarioProductTraces.Clear();

            var result = await simulatorScenarioScriptRunner.RunTenProductsFifthNgAsync();
            if (result.IsFailure || result.Value is null)
            {
                ScenarioValidationStatus = "Failed";
                ScenarioValidationSummary = result.Error ?? "Scenario runner failed.";
                AddEvent($"Scenario failed: {ScenarioValidationSummary}");
                SetError(ScenarioValidationSummary);
                return;
            }

            ApplyScenarioResult(result.Value);
            await RefreshRuntimeSnapshotAsync();
            await LoadManualTagsAsync();

            var message = result.Value.Passed
                ? "Scenario passed: 10 products, fifth NG"
                : "Scenario failed: check details";
            AddEvent(message);
            Log.LogInfo(LogModule.System, message);
        }, "Run real-line scenario validation");
    }

    private async Task LoadManualTagsAsync()
    {
        var selectedName = SelectedManualTag?.Name;
        var tags = await tagQueryService.GetAllTagsAsync();
        var writableTags = tags
            .Where(x => x.IsWritable)
            .OrderBy(x => x.Name)
            .Select(SimulatorTagOption.FromTag)
            .ToArray();

        ManualTags.Clear();
        foreach (var tag in writableTags)
        {
            ManualTags.Add(tag);
        }

        SelectedManualTag =
            ManualTags.FirstOrDefault(x => x.Name == selectedName)
            ?? ManualTags.FirstOrDefault(x => x.Name == "Pressure.Value")
            ?? ManualTags.FirstOrDefault();
        SelectedManualTagName = SelectedManualTag?.Name;
    }

    private void ApplyScenarioResult(SimulatorScenarioResult result)
    {
        ScenarioValidationStatus = result.Passed ? "Passed" : "Failed";
        ScenarioValidationSummary =
            $"{result.ScenarioName}: Production={result.ProductionCount}, OK={result.OkCount}, NG={result.NgCount}, Alarms={result.VisionNgAlarmCount}, MES VisionTasks={result.MesVisionUploadTaskCount}";

        ScenarioChecks.Clear();
        foreach (var check in result.Checks)
            ScenarioChecks.Add(ScenarioCheckItemViewModel.FromCheck(check));

        ScenarioProductTraces.Clear();
        foreach (var trace in result.ProductTraces.OrderBy(x => x.Sequence))
            ScenarioProductTraces.Add(ScenarioProductTraceItemViewModel.FromTrace(trace));
    }

    private async Task RefreshRuntimeSnapshotAsync()
    {
        var snapshot = await simulatorRuntimeLoopService.GetSnapshotAsync();
        IsSimulatorRunning = snapshot.IsRunning;
        SimulationTickInterval = snapshot.Options.TickIntervalMs;
        LoadProfileName = snapshot.Options.LoadProfileName;
        SimulationTickCount = snapshot.TickCount;
        LastTickAtText = snapshot.LastTickAt?.ToLocalTime().ToString("HH:mm:ss") ?? "-";
        LineSimulationState = snapshot.LineState;
        CurrentWorkOrderNo = snapshot.CurrentWorkOrderNo;
        TotalTagCount = snapshot.TotalTagCount;
        ChangedTagCountPerSecond = snapshot.ChangedTagCountPerSecond;
        GeneratedProducts = snapshot.GeneratedProducts;
        InspectionCount = snapshot.InspectionCount;
        OkCount = snapshot.OkCount;
        NgCount = snapshot.NgCount;
        ActiveAlarmCount = snapshot.ActiveAlarmCount;
        MesQueueDepth = snapshot.MesQueueDepth;
        HistorianQueueDepth = snapshot.HistorianQueueDepth;
        DroppedHistoryCount = snapshot.DroppedHistoryCount;
        StartCommandPhase = snapshot.StartCommand.Phase;
        StopCommandPhase = snapshot.StopCommand.Phase;
        ResetCommandPhase = snapshot.ResetCommand.Phase;
        CommandHandshakeSummary =
            $"Start {FormatCommand(snapshot.StartCommand)} | Stop {FormatCommand(snapshot.StopCommand)} | Reset {FormatCommand(snapshot.ResetCommand)}";
        VisionHandshakeSummary =
            $"{snapshot.VisionHandshake.Phase} TriggerId={snapshot.VisionHandshake.TriggerId} Product={snapshot.VisionHandshake.ProductSn} Result={snapshot.VisionHandshake.Result} Elapsed={snapshot.VisionHandshake.ElapsedMs:0}ms";
        EjectorSummary =
            $"{snapshot.Ejector.Phase} Blocked={snapshot.Ejector.LineBlocked} Actuate={snapshot.Ejector.Actuate} Home={snapshot.Ejector.Home} Duration={snapshot.Ejector.BlockedDurationMs:0}ms";
        IsReadyToStart = snapshot.StartCondition.ReadyToStart;
        StartRejectReason = snapshot.StartCondition.RejectReason;
        StartConditionSummary =
            $"Ready={snapshot.StartCondition.ReadyToStart} PLC={snapshot.StartCondition.PlcConnected} Vision={snapshot.StartCondition.VisionOnline} MES={snapshot.StartCondition.MesOnline} WO={snapshot.StartCondition.WorkOrderLoaded} Recipe={snapshot.StartCondition.RecipeMatched} Auto={snapshot.StartCondition.AutoMode} Clear={snapshot.StartCondition.LineClear}";
        WipSummary = snapshot.WipProducts.Count == 0
            ? "-"
            : string.Join(" | ", snapshot.WipProducts.Take(3).Select(x => $"{x.ProductSn}:{x.Station}/{x.Status}/{x.LastResult}"));
        LastScenario = snapshot.LastScenario;
        LastSimulationEvent = snapshot.LastEvent;
    }

    private static string FormatCommand(CommandHandshakeSnapshot command)
    {
        var detail = command.Error
            ? $" Error={command.ErrorCode}"
            : command.Done
                ? " Done"
                : command.Ack
                    ? " Ack"
                    : command.Request
                        ? " Request"
                        : string.Empty;

        return $"{command.Phase}{detail}";
    }

    private void AddEvent(string message)
    {
        LastSimulationEvent = message;
        SimulationEventLogs.Insert(0, $"{DateTime.Now:HH:mm:ss} {message}");

        while (SimulationEventLogs.Count > 100)
        {
            SimulationEventLogs.RemoveAt(SimulationEventLogs.Count - 1);
        }
    }

    private static bool TryConvertManualValue(
        TagDataType dataType,
        string input,
        out object value,
        out string error)
    {
        error = string.Empty;
        input = input.Trim();

        switch (dataType)
        {
            case TagDataType.Bool:
                if (bool.TryParse(input, out var boolValue))
                {
                    value = boolValue;
                    return true;
                }

                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var boolInt) &&
                    boolInt is 0 or 1)
                {
                    value = boolInt == 1;
                    return true;
                }

                error = "写入失败：当前 Tag 是 Bool 类型，只能输入 true、false、1 或 0。";
                break;

            case TagDataType.Int16:
                if (short.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shortValue))
                {
                    value = shortValue;
                    return true;
                }

                error = "写入失败：当前 Tag 是 Int16 类型，请输入 -32768 到 32767 之间的整数。";
                break;

            case TagDataType.Int32:
                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                {
                    value = intValue;
                    return true;
                }

                error = "写入失败：当前 Tag 是 Int32 类型，请输入合法整数。";
                break;

            case TagDataType.Float32:
                if (float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatValue))
                {
                    value = floatValue;
                    return true;
                }

                error = "写入失败：当前 Tag 是 Float32 类型，请输入合法小数，例如 0.85。";
                break;

            case TagDataType.Float64:
                if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
                {
                    value = doubleValue;
                    return true;
                }

                error = "写入失败：当前 Tag 是 Float64 类型，请输入合法小数，例如 0.85。";
                break;

            case TagDataType.DateTime:
                if (DateTime.TryParse(input, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateTimeValue))
                {
                    value = dateTimeValue;
                    return true;
                }

                error = "写入失败：当前 Tag 是 DateTime 类型，请输入合法时间。";
                break;

            case TagDataType.String:
                value = input;
                return true;
        }

        value = input;
        return false;
    }
}

public sealed class SimulatorTagOption
{
    public string Name { get; }
    public string DisplayName { get; }
    public TagDataType DataType { get; }
    public string CurrentValue { get; }
    public string DisplayText => $"{Name} ({CurrentValue})";

    private SimulatorTagOption(string name, string displayName, TagDataType dataType, string currentValue)
    {
        Name = name;
        DisplayName = displayName;
        DataType = dataType;
        CurrentValue = currentValue;
    }

    public static SimulatorTagOption FromTag(Tag tag)
    {
        return new SimulatorTagOption(
            tag.Name,
            tag.DisplayName,
            tag.DataType,
            tag.CurrentValue.Value?.ToString() ?? string.Empty);
    }

    public override string ToString() => DisplayText;
}

public sealed class ScenarioCheckItemViewModel
{
    public string Name { get; }
    public string Expected { get; }
    public string Actual { get; }
    public bool Passed { get; }
    public string StatusText => Passed ? "PASS" : "FAIL";

    private ScenarioCheckItemViewModel(
        string name,
        string expected,
        string actual,
        bool passed)
    {
        Name = name;
        Expected = expected;
        Actual = actual;
        Passed = passed;
    }

    public static ScenarioCheckItemViewModel FromCheck(SimulatorScenarioCheck check) =>
        new(check.Name, check.Expected, check.Actual, check.Passed);
}

public sealed class ScenarioProductTraceItemViewModel
{
    public int Sequence { get; }
    public string ProductSn { get; }
    public string TriggerId { get; }
    public string ResultTriggerId { get; }
    public string Result { get; }
    public bool EjectorActuated { get; }
    public bool LineBlocked { get; }
    public string EjectorText => EjectorActuated ? "Yes" : "-";
    public string LineBlockedText => LineBlocked ? "Yes" : "-";

    private ScenarioProductTraceItemViewModel(
        int sequence,
        string productSn,
        string triggerId,
        string resultTriggerId,
        string result,
        bool ejectorActuated,
        bool lineBlocked)
    {
        Sequence = sequence;
        ProductSn = productSn;
        TriggerId = triggerId;
        ResultTriggerId = resultTriggerId;
        Result = result;
        EjectorActuated = ejectorActuated;
        LineBlocked = lineBlocked;
    }

    public static ScenarioProductTraceItemViewModel FromTrace(SimulatorScenarioProductTrace trace) =>
        new(
            trace.Sequence,
            trace.ProductSn,
            trace.TriggerId,
            trace.ResultTriggerId,
            trace.Result,
            trace.EjectorActuated,
            trace.LineBlocked);
}
