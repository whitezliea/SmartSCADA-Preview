using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Vision;

namespace SmartScada.App.ViewModels.Pages.Vision;

public partial class VisionViewModel : PageViewModelBase
{
    private readonly IVisionApplicationService visionService;
    private readonly IInspectionResultWorkflowService inspectionResultWorkflow;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;
    private readonly INavigationService navigationService;
    private readonly DispatcherTimer refreshTimer;

    public override string PageKey => "Vision";

    [ObservableProperty]
    private string connectionStatus = "Connected";

    [ObservableProperty]
    private string visionRunState = "Idle";

    [ObservableProperty]
    private string currentRecipe = string.Empty;

    [ObservableProperty]
    private string selectedRecipe = string.Empty;

    [ObservableProperty]
    private InspectionResultItemViewModel? latestInspectionResult;

    [ObservableProperty]
    private VisionStatisticsViewModel visionStatistics = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChangeRecipeCommand))]
    private bool isChangingRecipe;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartInspectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(PauseInspectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopInspectionCommand))]
    private bool isInspectionRunning;

    [ObservableProperty]
    private string operationMessage = string.Empty;

    public ObservableCollection<string> AvailableRecipes { get; } = new();
    public ObservableCollection<InspectionResultItemViewModel> InspectionHistory { get; } = new();

    public VisionViewModel(
        IVisionApplicationService visionService,
        IInspectionResultWorkflowService inspectionResultWorkflow,
        IDialogService dialogService,
        IToastService toastService,
        INavigationService navigationService,
        IAppRuntimeLogService logService)
    {
        this.visionService = visionService;
        this.inspectionResultWorkflow = inspectionResultWorkflow;
        this.dialogService = dialogService;
        this.toastService = toastService;
        this.navigationService = navigationService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "VisionViewModel 构造完成");

        Title = "视觉系统";

        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        refreshTimer.Tick += async (_, _) => await RefreshVisionSilentlyAsync();
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        ScadaLogger.Debug("Vision(视觉系统) 页面初始化，启动2秒定时刷新");
        await RefreshAsync();
        refreshTimer.Start();
    }

    public override async Task RefreshAsync()
    {
        ScadaLogger.Debug("Vision: 手动刷新视觉状态");
        await RunBusyAsync(RefreshVisionDataAsync, "正在刷新视觉状态...");
    }

    public override Task OnNavigatedFromAsync()
    {
        ScadaLogger.Debug("Vision: 离开页面，停止定时刷新");
        refreshTimer.Stop();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RefreshVisionAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【刷新状态】按钮");
        await RefreshAsync();
        toastService.ShowInfo("视觉状态已刷新");
    }

    [RelayCommand(CanExecute = nameof(CanChangeRecipe))]
    private async Task ChangeRecipeAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRecipe))
        {
            toastService.ShowWarning("请先选择 Recipe");
            return;
        }

        ScadaLogger.Debug($"Vision: 用户点击【切换 Recipe】→ {SelectedRecipe}");

        if (!string.Equals(ConnectionStatus, "Connected", StringComparison.OrdinalIgnoreCase))
        {
            toastService.ShowError("视觉系统未连接");
            return;
        }

        var confirmed = await dialogService.ConfirmAsync(
            "切换 Recipe",
            $"确认切换到 {SelectedRecipe} 吗？");

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsChangingRecipe = true;
            OperationMessage = "正在切换 Recipe...";

            await RunBusyAsync(async () =>
            {
                var result = await visionService.ChangeRecipeAsync(SelectedRecipe);
                if (result.IsFailure)
                {
                    OperationMessage = result.Error ?? "Recipe 切换失败";
                    toastService.ShowError(OperationMessage);
                    return;
                }

                CurrentRecipe = SelectedRecipe;
                OperationMessage = $"Recipe 已切换为 {CurrentRecipe}";
                Log.LogInfo(LogModule.Command, $"视觉 Recipe 切换: {CurrentRecipe}");
                toastService.ShowSuccess("Recipe 切换成功");
            }, "正在切换 Recipe...");
        }
        finally
        {
            IsChangingRecipe = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartInspection))]
    private async Task StartInspectionAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【启动检测】按钮");
        await ExecuteVisionCommandAsync(
            "启动检测",
            () => visionService.StartInspectionAsync(),
            "检测已启动",
            handleLatestInspectionResult: true);
    }

    [RelayCommand(CanExecute = nameof(CanPauseInspection))]
    private async Task PauseInspectionAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【暂停检测】按钮");
        await ExecuteVisionCommandAsync(
            "暂停检测",
            () => visionService.PauseInspectionAsync(),
            "检测已暂停");
    }

    [RelayCommand(CanExecute = nameof(CanStopInspection))]
    private async Task StopInspectionAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【停止检测】按钮");
        await ExecuteVisionCommandAsync(
            "停止检测",
            () => visionService.StopInspectionAsync(),
            "检测已停止");
    }

    [RelayCommand]
    private async Task ReconnectVisionAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【重连视觉】按钮");
        await ExecuteVisionCommandAsync(
            "重连视觉",
            () => visionService.ReconnectAsync(),
            "视觉系统已重连");
    }

    [RelayCommand]
    private async Task UploadInspectionResultAsync()
    {
        if (LatestInspectionResult is null)
        {
            return;
        }

        ScadaLogger.Debug($"Vision: 用户点击【上传检测结果】→ {LatestInspectionResult.ResultId}");
        var result = await visionService.UploadInspectionResultAsync(LatestInspectionResult.ResultId);
        if (result.IsFailure)
        {
            OperationMessage = result.Error ?? "上传失败";
            toastService.ShowError(OperationMessage);
            return;
        }

        LatestInspectionResult.MesUploadStatus = "Uploaded";
        OperationMessage = $"检测结果已上传 MES：{LatestInspectionResult.ResultId}";
        toastService.ShowSuccess("检测结果已上传 MES");
    }

    [RelayCommand]
    private Task NavigateToAlarmAsync()
    {
        ScadaLogger.Debug("Vision: 用户点击【查看报警】→ AlarmCenter(Active)");
        return navigationService.NavigateToAsync<AlarmCenterViewModel>("Active");
    }

    private async Task ExecuteVisionCommandAsync(
        string confirmTitle,
        Func<Task<SmartScada.Domain.Common.Result>> action,
        string successMessage,
        bool handleLatestInspectionResult = false)
    {
        if (!string.Equals(ConnectionStatus, "Connected", StringComparison.OrdinalIgnoreCase))
        {
            toastService.ShowError("视觉系统未连接");
            return;
        }

        var confirmed = await dialogService.ConfirmAsync(confirmTitle, $"确认执行 {confirmTitle} 吗？");
        if (!confirmed)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await action();
            if (result.IsFailure)
            {
                OperationMessage = result.Error ?? $"{confirmTitle}失败";
                toastService.ShowError(OperationMessage);
                return;
            }

            OperationMessage = successMessage;
            Log.LogInfo(LogModule.Command, $"视觉命令执行成功: {confirmTitle}");
            toastService.ShowSuccess(successMessage);

            if (handleLatestInspectionResult)
            {
                var latest = await visionService.GetLatestResultAsync();
                if (latest is not null)
                    await inspectionResultWorkflow.HandleInspectionResultAsync(latest);
            }

            await RefreshVisionDataAsync();
        }, $"正在执行 {confirmTitle}...");
    }

    private async Task RefreshVisionSilentlyAsync()
    {
        if (IsBusy || IsChangingRecipe)
        {
            return;
        }

        await RefreshVisionDataAsync();
    }

    private async Task RefreshVisionDataAsync()
    {
        var recipes = await visionService.GetRecipesAsync();
        var state = await visionService.GetVisionStateAsync();
        var history = await visionService.GetRecentResultsAsync(20);
        var latest = await visionService.GetLatestResultAsync();

        AvailableRecipes.Clear();
        foreach (var recipe in recipes)
        {
            AvailableRecipes.Add(recipe.Id);
        }

        if (string.IsNullOrWhiteSpace(CurrentRecipe))
        {
            CurrentRecipe = latest?.RecipeId ?? AvailableRecipes.FirstOrDefault() ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(SelectedRecipe))
        {
            SelectedRecipe = CurrentRecipe;
        }

        VisionRunState = state.ToString();
        ConnectionStatus = state == VisionState.Error ? "Disconnected" : "Connected";
        IsInspectionRunning = state is VisionState.Running or VisionState.Inspecting or VisionState.Processing;

        InspectionHistory.Clear();
        foreach (var item in history.Select(x => new InspectionResultItemViewModel(x)))
        {
            InspectionHistory.Add(item);
        }

        LatestInspectionResult = latest is null ? null : new InspectionResultItemViewModel(latest);
        VisionStatistics = new VisionStatisticsViewModel
        {
            TotalCount = InspectionHistory.Count,
            OkCount = InspectionHistory.Count(x => x.Result == "OK"),
            NgCount = InspectionHistory.Count(x => x.Result == "NG")
        };
    }

    private bool CanChangeRecipe() => !IsChangingRecipe && !string.IsNullOrWhiteSpace(SelectedRecipe);
    private bool CanStartInspection() => !IsInspectionRunning;
    private bool CanPauseInspection() => IsInspectionRunning;
    private bool CanStopInspection() => VisionRunState is "Running" or "Paused" or "Inspecting" or "Processing";
}
