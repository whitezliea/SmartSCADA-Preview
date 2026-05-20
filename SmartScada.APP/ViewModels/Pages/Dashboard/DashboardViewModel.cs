using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.App.ViewModels.Pages.Vision;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Tags;
using SmartScada.Domain.Vision;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class DashboardViewModel : PageViewModelBase
{
    private readonly IMesApplicationService mesService;
    private readonly IProductionContextService productionContext;
    private readonly ISystemRuntimeService runtimeService;
    private readonly INavigationService navigationService;
    private readonly IDeviceQueryService deviceQueryService;
    private readonly ITagQueryService tagQueryService;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly IVisionApplicationService visionService;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;
    private readonly RuntimeOptions runtimeOptions;
    private readonly DispatcherTimer refreshTimer;

    public override string PageKey => "Dashboard";

    [ObservableProperty]
    private string lineStatus = "Stopped";

    [ObservableProperty]
    private string plcStatus = "Offline";

    [ObservableProperty]
    private string visionStatus = "Idle";

    [ObservableProperty]
    private string mesStatus = "Disconnected";

    [ObservableProperty]
    private WorkOrderSummaryViewModel? currentWorkOrder;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartProductionCommand))]
    private bool canStartProduction;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopProductionCommand))]
    private bool canStopProduction;

    [ObservableProperty]
    private bool isLoadingWorkOrder;

    [ObservableProperty]
    private DashboardAlarmSummaryViewModel alarmSummary = new();

    [ObservableProperty]
    private DashboardVisionResultViewModel latestVisionResult = new();

    [ObservableProperty]
    private string runtimeModeNotice = "Simulation 模式：PLC、Vision、MES 均使用模拟实现。";

    public ObservableCollection<StatusCardViewModel> StatusCards { get; } = new();
    public ObservableCollection<DashboardMetricViewModel> ProductionMetrics { get; } = new();
    public ObservableCollection<DashboardDeviceStatusViewModel> KeyDeviceStatuses { get; } = new();
    public ObservableCollection<DashboardTagValueViewModel> KeyTagValues { get; } = new();

    public DashboardViewModel(
        IMesApplicationService mesService,
        IProductionContextService productionContext,
        ISystemRuntimeService runtimeService,
        INavigationService navigationService,
        IDeviceQueryService deviceQueryService,
        ITagQueryService tagQueryService,
        IAlarmQueryService alarmQueryService,
        IVisionApplicationService visionService,
        IDialogService dialogService,
        IToastService toastService,
        RuntimeOptions runtimeOptions,
        IAppRuntimeLogService logService) 
    {
        this.mesService = mesService;
        this.productionContext = productionContext;
        this.runtimeService = runtimeService;
        this.navigationService = navigationService;
        this.deviceQueryService = deviceQueryService;
        this.tagQueryService = tagQueryService;
        this.alarmQueryService = alarmQueryService;
        this.visionService = visionService;
        this.dialogService = dialogService;
        this.toastService = toastService;
        this.runtimeOptions = runtimeOptions;

        InjectLog(logService);

        Log.LogDebug(LogModule.ViewModel, "DashboardViewModel 构造完成");

        Title = "总览";
        RuntimeModeNotice = runtimeOptions.IsRealPlc
            ? "RealPlc 模式：PLC / Tag 来自真实 Communication，MES 使用真实 HTTP；Vision 当前仍为模拟实现。"
            : "Simulation 模式：PLC、Vision、MES 均使用模拟实现，适合无硬件演示完整闭环。";

        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        refreshTimer.Tick += async (_, _) =>
        {
            if (!IsBusy)
                await RefreshAsync();
        };
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        ScadaLogger.Debug("Dashboard(总览) 页面初始化，开始加载数据");
        await RefreshAsync();
        refreshTimer.Start();
    }

    public override Task OnNavigatedFromAsync()
    {
        refreshTimer.Stop();
        return Task.CompletedTask;
    }

    public override async Task RefreshAsync()
    {
        await RunBusyAsync(async () =>
        {
            var state = await runtimeService.GetCurrentStateAsync();
            var tags = await tagQueryService.GetAllTagsAsync();
            var devices = await deviceQueryService.GetAllDevicesAsync();
            var activeAlarms = await alarmQueryService.GetActiveAlarmsAsync();
            var latestVision = await visionService.GetLatestResultAsync();
            var productionResult = await productionContext.GetCurrentProductionResultAsync();
            var contextWorkOrder = await productionContext.GetCurrentWorkOrderAsync();

            LineStatus = state.LineStatus.ToString();
            PlcStatus = state.PlcStatus.ToString();
            VisionStatus = state.VisionStatus.ToString();
            MesStatus = state.MesStatus.ToString();

            CurrentWorkOrder = contextWorkOrder is null ? CurrentWorkOrder : new WorkOrderSummaryViewModel
            {
                WorkOrderNo = contextWorkOrder.WorkOrderNo,
                ProductCode = contextWorkOrder.ProductCode,
                RecipeName = contextWorkOrder.RecipeName,
                TargetQuantity = contextWorkOrder.TargetQuantity,
                ProducedQuantity = contextWorkOrder.ProducedQuantity,
                Status = contextWorkOrder.Status.ToString()
            };

            RefreshStatusCards();
            RefreshProductionMetrics(productionResult);
            RefreshDevices(devices);
            RefreshTags(tags);
            RefreshAlarmSummary(activeAlarms);
            RefreshLatestVisionResult(latestVision);
            UpdateCommandStates();
        }, "正在刷新总览数据...");
    }

    [RelayCommand]
    private async Task FetchWorkOrderAsync()
    {
        ScadaLogger.Debug("Dashboard: 用户点击【获取工单】按钮");
        IsLoadingWorkOrder = true;
        await RunBusyAsync(async () =>
        {
            var workOrder = await mesService.FetchCurrentWorkOrderAsync();

            if (workOrder is not null)
            {
                await productionContext.SetCurrentWorkOrderAsync(workOrder);
                CurrentWorkOrder = new WorkOrderSummaryViewModel
                {
                    WorkOrderNo = workOrder.WorkOrderNo,
                    ProductCode = workOrder.ProductCode,
                    RecipeName = workOrder.RecipeName,
                    TargetQuantity = workOrder.TargetQuantity,
                    ProducedQuantity = workOrder.ProducedQuantity,
                    Status = workOrder.Status.ToString()
                };

                toastService.ShowSuccess("已获取当前工单");
                await PromptRecipeChangeAsync(workOrder.RecipeName);
                UpdateCommandStates();
            }
            else
            {
                toastService.ShowWarning("MES 当前没有可用工单");
            }
        }, "正在获取工单...");
        IsLoadingWorkOrder = false;
    }

    [RelayCommand(CanExecute = nameof(CanStartProduction))]
    private Task StartProductionAsync()
    {
        ScadaLogger.Debug("Dashboard: 用户点击【启动生产】按钮");
        return RunBusyAsync(async () =>
        {
            if (CurrentWorkOrder is null)
            {
                SetError("请先获取工单，再开始生产。");
                toastService.ShowWarning("请先获取工单");
                return;
            }

            if (!string.Equals(PlcStatus, "Online", StringComparison.OrdinalIgnoreCase))
            {
                SetError("PLC / 模拟器当前不在线，不能开始生产。");
                toastService.ShowError("PLC / 模拟器不在线");
                return;
            }

            var confirmed = await dialogService.ConfirmAsync(
                "开始生产",
                $"确认启动工单 {CurrentWorkOrder.WorkOrderNo} 吗？");

            if (!confirmed)
            {
                return;
            }

            var result = await runtimeService.StartProductionAsync();
            if (result.IsFailure)
            {
                SetError(result.Error ?? "启动生产失败。");
                toastService.ShowError(ErrorMessage ?? "启动生产失败");
                return;
            }

            CurrentWorkOrder.Status = "In Production";
            toastService.ShowSuccess("生产已启动");
            Log.LogInfo(LogModule.Command, $"Dashboard 启动生产: {CurrentWorkOrder.WorkOrderNo}");
            await RefreshAsync();
        }, "正在启动生产...");
    }

    [RelayCommand(CanExecute = nameof(CanStopProduction))]
    private Task StopProductionAsync()
    {
        ScadaLogger.Debug("Dashboard: 用户点击【停止生产】按钮");
        return RunBusyAsync(async () =>
        {
            var result = await runtimeService.StopProductionAsync();
            if (result.IsFailure)
            {
                SetError(result.Error ?? "停止生产失败。");
                toastService.ShowError(ErrorMessage ?? "停止生产失败");
                return;
            }

            if (CurrentWorkOrder is not null)
            {
                CurrentWorkOrder.Status = "Waiting";
            }

            toastService.ShowInfo("生产已停止");
            Log.LogInfo(LogModule.Command, "Dashboard 停止生产");
            await RefreshAsync();
        }, "正在停止生产...");
    }

    [RelayCommand]
    private Task ResetLineAsync()
    {
        ScadaLogger.Debug("Dashboard: 用户点击【复位】按钮(占位)");
        toastService.ShowInfo("Dashboard 已预留复位入口，后续接入 ResetLineCommand。");
        Log.LogInfo(LogModule.Command, "Dashboard 复位命令占位触发");
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task NavigateToDeviceAsync(DashboardDeviceStatusViewModel? item)
    {
        ScadaLogger.Debug($"Dashboard: 点击设备卡片 → DeviceMonitor, DeviceName={item?.DeviceName}");
        return navigationService.NavigateToAsync<DeviceMonitorViewModel>(item?.DeviceName);
    }

    [RelayCommand]
    private Task NavigateToTagAsync(DashboardTagValueViewModel? item)
    {
        ScadaLogger.Debug($"Dashboard: 点击 Tag 卡片 → TagMonitor, TagName={item?.TagName}");
        return navigationService.NavigateToAsync<TagMonitorViewModel>(item?.TagName);
    }

    [RelayCommand]
    private Task NavigateToAlarmCenterAsync()
    {
        ScadaLogger.Debug("Dashboard: 点击报警摘要 → AlarmCenter(Active)");
        return navigationService.NavigateToAsync<AlarmCenterViewModel>("Active");
    }

    [RelayCommand]
    private Task NavigateToVisionAsync()
    {
        ScadaLogger.Debug("Dashboard: 点击视觉结果 → Vision 页面");
        return navigationService.NavigateToAsync<VisionViewModel>();
    }

    [RelayCommand]
    private Task NavigateToMesAsync()
    {
        ScadaLogger.Debug("Dashboard: 点击 MES 入口(占位，未实现跳转)");
        toastService.ShowInfo("MES 页面模板尚未接入，当前只保留 Dashboard 命令入口。");
        return Task.CompletedTask;
    }

    private void RefreshStatusCards()
    {
        StatusCards.Clear();
        StatusCards.Add(new StatusCardViewModel("产线状态", LineStatus, LineStatus, GetStatusColor(LineStatus)));
        StatusCards.Add(new StatusCardViewModel("PLC", PlcStatus, PlcStatus, GetStatusColor(PlcStatus)));
        StatusCards.Add(new StatusCardViewModel("Vision", VisionStatus, VisionStatus, GetStatusColor(VisionStatus)));
        StatusCards.Add(new StatusCardViewModel("MES", MesStatus, MesStatus, GetStatusColor(MesStatus)));
    }

    private async Task PromptRecipeChangeAsync(string recipeName)
    {
        if (string.IsNullOrWhiteSpace(recipeName))
            return;

        var latest = await visionService.GetLatestResultAsync();
        if (string.Equals(latest?.RecipeId, recipeName, StringComparison.OrdinalIgnoreCase))
            return;

        var confirmed = await dialogService.ConfirmAsync(
            "切换视觉 Recipe",
            $"当前工单要求使用 {recipeName}，是否切换视觉 Recipe？");

        if (!confirmed)
            return;

        var result = await visionService.ChangeRecipeAsync(recipeName);
        if (result.IsSuccess)
        {
            toastService.ShowSuccess($"视觉 Recipe 已切换为 {recipeName}");
            Log.LogInfo(LogModule.Command, $"工单 Recipe 自动切换: {recipeName}");
        }
        else
        {
            toastService.ShowWarning(result.Error ?? "视觉 Recipe 切换失败");
        }
    }

    private void RefreshProductionMetrics(Domain.Mes.ProductionResult productionResult)
    {
        if (CurrentWorkOrder is not null)
        {
            CurrentWorkOrder.ProducedQuantity = productionResult.TotalQuantity;
        }

        ProductionMetrics.Clear();
        ProductionMetrics.Add(new DashboardMetricViewModel { Label = "目标数量", Value = (CurrentWorkOrder?.TargetQuantity ?? 0).ToString(CultureInfo.InvariantCulture) });
        ProductionMetrics.Add(new DashboardMetricViewModel { Label = "已完成", Value = productionResult.TotalQuantity.ToString(CultureInfo.InvariantCulture) });
        ProductionMetrics.Add(new DashboardMetricViewModel { Label = "OK", Value = productionResult.PassQuantity.ToString(CultureInfo.InvariantCulture) });
        ProductionMetrics.Add(new DashboardMetricViewModel { Label = "NG", Value = productionResult.FailQuantity.ToString(CultureInfo.InvariantCulture) });
        ProductionMetrics.Add(new DashboardMetricViewModel { Label = "良率", Value = $"{productionResult.Yield:0.0}%" });
    }

    private void RefreshDevices(IReadOnlyList<Domain.Devices.Device> devices)
    {
        KeyDeviceStatuses.Clear();

        foreach (var device in devices.Take(4))
        {
            KeyDeviceStatuses.Add(new DashboardDeviceStatusViewModel
            {
                DeviceName = device.Name,
                Status = device.Status.ToString(),
                Description = device.Type.ToString()
            });
        }

        if (KeyDeviceStatuses.Count < 4)
        {
            // Dashboard 演示占位数据：当前模拟器只有 PLC / Vision，后续可由真实设备配置替换。
            KeyDeviceStatuses.Add(new DashboardDeviceStatusViewModel { DeviceName = "Conveyor01", Status = LineStatus == "Running" ? "Running" : "Idle", Description = "Demo placeholder" });
            KeyDeviceStatuses.Add(new DashboardDeviceStatusViewModel { DeviceName = "Cylinder01", Status = "Home", Description = "Demo placeholder" });
            KeyDeviceStatuses.Add(new DashboardDeviceStatusViewModel { DeviceName = "Robot01", Status = "Idle", Description = "Demo placeholder" });
        }
    }

    private void RefreshTags(IReadOnlyList<Tag> tags)
    {
        KeyTagValues.Clear();
        AddTagValue(tags, "Line.Speed", "m/s", "1.2");
        AddTagValue(tags, "Process.Pressure", "MPa", null);
        AddTagValue(tags, "Process.Temperature", "℃", null);
        AddTagValue(tags, "Production.Count", string.Empty, null);
    }

    private void RefreshAlarmSummary(IReadOnlyList<Alarm> activeAlarms)
    {
        AlarmSummary = new DashboardAlarmSummaryViewModel
        {
            CriticalCount = activeAlarms.Count(x => x.Level is AlarmLevel.Critical or AlarmLevel.Emergency),
            WarningCount = activeAlarms.Count(x => x.Level == AlarmLevel.Warning),
            LatestAlarm = activeAlarms.FirstOrDefault()?.Message ?? "None"
        };
    }

    private void RefreshLatestVisionResult(InspectionResult? latestVision)
    {
        LatestVisionResult = new DashboardVisionResultViewModel
        {
            Result = latestVision?.Status switch
            {
                InspectionStatus.Pass => "OK",
                InspectionStatus.Fail => "NG",
                InspectionStatus.Error => "Error",
                null => "None",
                _ => latestVision.Status.ToString()
            },
            Defect = latestVision?.Defects.FirstOrDefault()?.Description ?? "None",
            InspectedTime = latestVision?.InspectedAt.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture) ?? "--"
        };
    }

    private void AddTagValue(IReadOnlyList<Tag> tags, string tagName, string unit, string? fallbackValue)
    {
        var tag = tags.FirstOrDefault(x => x.Name == tagName);

        KeyTagValues.Add(new DashboardTagValueViewModel
        {
            TagName = tagName,
            Value = FormatTagValue(tag?.CurrentValue.Value, fallbackValue),
            Unit = unit,
            Quality = tag?.Quality.ToString() ?? "Good"
        });
    }

    private void UpdateCommandStates()
    {
        CanStartProduction = CurrentWorkOrder is not null
            && string.Equals(PlcStatus, "Online", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(LineStatus, "Running", StringComparison.OrdinalIgnoreCase);

        CanStopProduction = string.Equals(LineStatus, "Running", StringComparison.OrdinalIgnoreCase);
    }

    private static int ReadInt(IReadOnlyList<Tag> tags, string tagName)
    {
        var value = tags.FirstOrDefault(x => x.Name == tagName)?.CurrentValue.Value;

        return value switch
        {
            int i => i,
            long l => (int)l,
            double d => (int)d,
            string s when int.TryParse(s, out var parsed) => parsed,
            _ => 0
        };
    }

    private static string FormatTagValue(object? value, string? fallbackValue)
    {
        if (value is null)
        {
            return fallbackValue ?? "--";
        }

        return value switch
        {
            double d => d.ToString("0.##", CultureInfo.InvariantCulture),
            float f => f.ToString("0.##", CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "--"
        };
    }

    private static string GetStatusColor(string status)
    {
        return status.ToLowerInvariant() switch
        {
            "online" or "running" or "connected" or "ready" or "inspect" or "inspecting" => "#25D366",
            "warning" or "maintenance" or "idle" => "#FFD166",
            "offline" or "stopped" or "disconnected" or "error" or "fault" => "#FF6B6B",
            _ => "#8E9AAF"
        };
    }
}
