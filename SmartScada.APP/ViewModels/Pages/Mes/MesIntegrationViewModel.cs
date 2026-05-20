using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Mes;

namespace SmartScada.App.ViewModels.Pages.Mes;

public partial class MesIntegrationViewModel : PageViewModelBase
{
    private readonly IMesApplicationService mesService;
    private readonly IMesUploadQueueService mesUploadQueueService;
    private readonly IProductionContextService productionContext;
    private readonly IVisionApplicationService visionService;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;

    public override string PageKey => "MES";

    [ObservableProperty]
    private string mesConnectionStatus = "Disconnected";

    [ObservableProperty]
    private string mesBaseUrl = "http://mock-mes/api";

    [ObservableProperty]
    private bool isMockMesEnabled = true;

    [ObservableProperty]
    private MesWorkOrderViewModel? currentWorkOrder;

    [ObservableProperty]
    private MesUploadTaskViewModel? selectedUploadTask;

    [ObservableProperty]
    private bool isTestingConnection;

    [ObservableProperty]
    private bool isFetchingWorkOrder;

    [ObservableProperty]
    private bool isUploading;

    [ObservableProperty]
    private string operationMessage = string.Empty;

    public ObservableCollection<MesUploadTaskViewModel> UploadTasks { get; } = new();
    public ObservableCollection<MesApiCallLogViewModel> ApiCallLogs { get; } = new();

    public MesIntegrationViewModel(
        IMesApplicationService mesService,
        IMesUploadQueueService mesUploadQueueService,
        IProductionContextService productionContext,
        IVisionApplicationService visionService,
        IDialogService dialogService,
        IToastService toastService,
        IAppRuntimeLogService logService)
    {
        this.mesService = mesService;
        this.mesUploadQueueService = mesUploadQueueService;
        this.productionContext = productionContext;
        this.visionService = visionService;
        this.dialogService = dialogService;
        this.toastService = toastService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "MesIntegrationViewModel 构造完成");

        Title = "MES 集成";
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        ScadaLogger.Debug("MES(MES 集成) 页面初始化，开始加载数据");
        await RefreshAsync();
    }

    public override async Task RefreshAsync()
    {
        await RunBusyAsync(async () =>
        {
            await RefreshWorkOrderAsync();
            await RefreshUploadTasksAsync();
            await RefreshApiLogsAsync();
            MesConnectionStatus = "Connected";
        }, "正在刷新 MES 状态...");
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        ScadaLogger.Debug("MES: 用户点击【测试连接】按钮");
        try
        {
            IsTestingConnection = true;
            var result = await mesService.TestConnectionAsync();
            MesConnectionStatus = result.IsSuccess ? "Connected" : "Disconnected";
            OperationMessage = result.IsSuccess ? "MES 连接测试成功" : result.Error ?? "MES 连接测试失败";
            toastService.ShowInfo(OperationMessage);
            await RefreshApiLogsAsync();
        }
        finally
        {
            IsTestingConnection = false;
        }
    }

    [RelayCommand]
    private async Task FetchWorkOrderAsync()
    {
        ScadaLogger.Debug("MES: 用户点击【获取工单】按钮");
        try
        {
            IsFetchingWorkOrder = true;
            var workOrder = await mesService.FetchCurrentWorkOrderAsync();
            if (workOrder is not null)
            {
                await productionContext.SetCurrentWorkOrderAsync(workOrder);
                await PromptRecipeChangeAsync(workOrder.RecipeName);
            }

            await RefreshWorkOrderAsync();
            await RefreshApiLogsAsync();
            OperationMessage = CurrentWorkOrder is null ? "未获取到工单" : $"已获取工单 {CurrentWorkOrder.WorkOrderNo}";
            toastService.ShowSuccess(OperationMessage);
        }
        finally
        {
            IsFetchingWorkOrder = false;
        }
    }

    [RelayCommand]
    private async Task UploadProductionResultAsync()
    {
        if (CurrentWorkOrder is null)
        {
            toastService.ShowWarning("请先获取工单");
            return;
        }

        ScadaLogger.Debug($"MES: 用户点击【上传生产结果】→ {CurrentWorkOrder.WorkOrderNo}");
        await UploadAsync(async () =>
        {
            var result = await productionContext.GetCurrentProductionResultAsync();
            await mesUploadQueueService.EnqueueAsync(new MesUploadRequest(
                "ProductionResult",
                result.WorkOrderNo,
                $"ProductionResult-{result.WorkOrderNo}-{result.RecordedAt:yyyyMMddHHmmss}",
                JsonSerializer.Serialize(new
                {
                    workOrderNo = result.WorkOrderNo,
                    passQuantity = result.PassQuantity,
                    failQuantity = result.FailQuantity,
                    recordedAt = result.RecordedAt
                })));

            return SmartScada.Domain.Common.Result.Success();
        }, "上传生产结果");
    }

    [RelayCommand]
    private async Task UploadVisionResultAsync()
    {
        if (CurrentWorkOrder is null)
        {
            toastService.ShowWarning("请先获取工单");
            return;
        }

        ScadaLogger.Debug($"MES: 用户点击【上传视觉结果】→ {CurrentWorkOrder.WorkOrderNo}");
        var latest = await visionService.GetLatestResultAsync();
        if (latest is null)
        {
            toastService.ShowWarning("当前没有可上传的视觉结果");
            return;
        }

        await UploadAsync(
            async () =>
            {
                await mesUploadQueueService.EnqueueAsync(new MesUploadRequest(
                    "VisionResult",
                    CurrentWorkOrder.WorkOrderNo,
                    latest.Id,
                    JsonSerializer.Serialize(new
                    {
                        resultId = latest.Id,
                        recipeId = latest.RecipeId,
                        status = latest.Status.ToString(),
                        inspectedAt = latest.InspectedAt
                    })));

                return SmartScada.Domain.Common.Result.Success();
            },
            "上传视觉结果");
    }

    [RelayCommand]
    private async Task UploadAlarmEventAsync()
    {
        ScadaLogger.Debug("MES: 用户点击【上传报警事件】按钮");
        await UploadAsync(
            async () =>
            {
                const string alarmId = "ALM-DEMO-CONVEYOR-OVERLOAD";
                await mesUploadQueueService.EnqueueAsync(new MesUploadRequest(
                    "AlarmEvent",
                    CurrentWorkOrder?.WorkOrderNo ?? "Unknown",
                    alarmId,
                    JsonSerializer.Serialize(new
                    {
                        alarmId,
                        source = "ManualMesPage",
                        raisedAt = DateTime.UtcNow
                    })));

                return SmartScada.Domain.Common.Result.Success();
            },
            "上传报警事件");
    }

    [RelayCommand]
    private async Task RetryFailedUploadsAsync()
    {
        ScadaLogger.Debug("MES: 用户点击【重试全部失败任务】按钮");
        await UploadAsync(
            async () =>
            {
                await mesUploadQueueService.RetryPendingAsync();
                return SmartScada.Domain.Common.Result.Success();
            },
            "重试失败任务");
    }

    [RelayCommand]
    private async Task RetrySingleUploadTaskAsync(MesUploadTaskViewModel? task)
    {
        if (task is null)
        {
            return;
        }

        ScadaLogger.Debug($"MES: 用户点击【重试单个任务】→ {task.Id}");
        await UploadAsync(
            async () =>
            {
                await mesUploadQueueService.RetryTaskAsync(task.Id);
                return SmartScada.Domain.Common.Result.Success();
            },
            $"重试任务 {task.Id}");
    }

    [RelayCommand]
    private void ClearApiLogs()
    {
        ScadaLogger.Debug("MES: 用户点击【清除 API 日志】按钮");
        ApiCallLogs.Clear();
        OperationMessage = "页面 API 日志已清空；模拟器内部日志仍会继续记录。";
    }

    private async Task UploadAsync(Func<Task<SmartScada.Domain.Common.Result>> action, string operationName)
    {
        try
        {
            IsUploading = true;
            OperationMessage = $"{operationName}中...";

            var result = await action();
            OperationMessage = result.IsSuccess ? $"{operationName}成功" : result.Error ?? $"{operationName}失败";

            if (result.IsSuccess)
            {
                toastService.ShowSuccess(OperationMessage);
                Log.LogInfo(LogModule.Command, OperationMessage);
            }
            else
            {
                toastService.ShowError(OperationMessage);
            }

            await RefreshUploadTasksAsync();
            await RefreshApiLogsAsync();
        }
        finally
        {
            IsUploading = false;
        }
    }

    private async Task RefreshWorkOrderAsync()
    {
        var workOrder = await productionContext.GetCurrentWorkOrderAsync();
        CurrentWorkOrder = workOrder is null ? null : MesWorkOrderViewModel.FromWorkOrder(workOrder);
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
            Log.LogInfo(LogModule.Command, $"MES 工单 Recipe 自动切换: {recipeName}");
        }
        else
        {
            toastService.ShowWarning(result.Error ?? "视觉 Recipe 切换失败");
        }
    }

    private async Task RefreshUploadTasksAsync()
    {
        var tasks = await mesService.GetUploadTasksAsync();
        UploadTasks.Clear();

        foreach (var task in tasks.OrderByDescending(x => x.CreatedAt))
        {
            UploadTasks.Add(new MesUploadTaskViewModel(task));
        }
    }

    private async Task RefreshApiLogsAsync()
    {
        var logs = await mesService.GetApiCallLogsAsync();
        ApiCallLogs.Clear();

        foreach (var log in logs)
        {
            ApiCallLogs.Add(new MesApiCallLogViewModel(log));
        }
    }
}
