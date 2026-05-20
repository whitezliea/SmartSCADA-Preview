using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Models.Enums;
using SmartScada.App.Models.Presentation;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Dashboard;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Logs;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace SmartScada.App.ViewModels.Shell;

public partial class MainShellViewModel : ViewModelBase
{
    private readonly NavigationStore navigationStore;
    private readonly INavigationService navigationService;
    private readonly DialogStore dialogStore;
    private readonly IDialogService dialogService;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly IAlarmCommandService alarmCommandService;
    private readonly HashSet<string> shownCriticalAlarmIds = new();
    private readonly DispatcherTimer criticalAlarmTimer;
    private bool isFirstCriticalAlarmScan = true;
    private bool isCriticalAlarmScanRunning;

    public TopStatusBarViewModel TopStatusBar { get; }
    public NavigationBarViewModel NavigationBar { get; }
    public BottomMessageBarViewModel BottomMessageBar { get; }
    public ObservableCollection<ToastMessage> ToastMessages { get; }

    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private string currentPageTitle = "总览";

    [ObservableProperty]
    private string globalSystemState = "Initializing";

    [ObservableProperty]
    private ViewModelBase? activeDialog;

    [ObservableProperty]
    private bool isDialogOpen;

    public MainShellViewModel(
        NavigationStore navigationStore,
        INavigationService navigationService,
        DialogStore dialogStore,
        IDialogService dialogService,
        ToastStore toastStore,
        TopStatusBarViewModel topStatusBar,
        NavigationBarViewModel navigationBar,
        BottomMessageBarViewModel bottomMessageBar,
        RuntimeOptions runtimeOptions,
        IAlarmQueryService alarmQueryService,
        IAlarmCommandService alarmCommandService,
        IAppRuntimeLogService logService)
    {
        this.navigationStore = navigationStore;
        this.navigationService = navigationService;
        this.dialogStore = dialogStore;
        this.dialogService = dialogService;
        this.alarmQueryService = alarmQueryService;
        this.alarmCommandService = alarmCommandService;

        TopStatusBar = topStatusBar;
        NavigationBar = navigationBar;
        BottomMessageBar = bottomMessageBar;
        ToastMessages = toastStore.Messages;
        Title = "SmartScada";
        GlobalSystemState = runtimeOptions.Mode;

        InjectLog(logService);
        ScadaLogger.Debug("MainShell 初始化完成，启动 Critical 报警定时扫描(每5秒)");

        this.navigationStore.CurrentPageChanged += OnCurrentPageChanged;
        this.dialogStore.CurrentDialogChanged += OnCurrentDialogChanged;

        criticalAlarmTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        criticalAlarmTimer.Tick += async (_, _) => await ScanCriticalAlarmsAsync();
        criticalAlarmTimer.Start();

        _ = NavigateToDashboardAsync();
    }

    private void OnCurrentPageChanged()
    {
        CurrentPage = navigationStore.CurrentPage;
        CurrentPageTitle = CurrentPage?.Title ?? "未选择页面";
        ScadaLogger.Debug($"Shell 当前页面切换为: {CurrentPageTitle}");
    }

    private void OnCurrentDialogChanged()
    {
        ActiveDialog = dialogStore.CurrentDialog;
        IsDialogOpen = dialogStore.IsOpen;
    }

    [RelayCommand]
    private async Task NavigateToDashboardAsync()
    {
        ScadaLogger.Debug("Shell 启动导航 → Dashboard(总览)");
        await navigationService.NavigateToAsync<DashboardViewModel>();
    }

    [RelayCommand]
    private void CloseDialog()
    {
        ScadaLogger.Debug("关闭弹窗对话框");
        dialogStore.Close();
    }

    private async Task ScanCriticalAlarmsAsync()
    {
        if (isCriticalAlarmScanRunning || IsDialogOpen)
        {
            return;
        }
        ScadaLogger.Debug("Critical 扫描开始...");
        try
        {
            isCriticalAlarmScanRunning = true;
            var activeAlarms = await alarmQueryService.GetActiveAlarmsAsync();
            var criticalAlarms = activeAlarms
                .Where(x => x.Level == AlarmLevel.Critical && x.Status == AlarmStatus.Active)
                .OrderByDescending(x => x.RaisedAt)
                .ToArray();

            if (isFirstCriticalAlarmScan)
            {
                foreach (var alarm in criticalAlarms)
                {
                    shownCriticalAlarmIds.Add(alarm.Id.Value);
                }

                isFirstCriticalAlarmScan = false;
                return;
            }

            var nextAlarm = criticalAlarms.FirstOrDefault(x => !shownCriticalAlarmIds.Contains(x.Id.Value));
            if (nextAlarm is null)
            {
                return;
            }

            shownCriticalAlarmIds.Add(nextAlarm.Id.Value);
            ScadaLogger.Debug($"检测到新的 Critical 报警: {nextAlarm.Id.Value} - {nextAlarm.Message}");
            await ShowCriticalAlarmDialogAsync(nextAlarm);
        }
        catch (Exception ex)
        {
            Log.LogError(LogModule.Exception, "Critical 报警弹窗扫描失败。", ex);
        }
        finally
        {
            isCriticalAlarmScanRunning = false;
        }
    }

    private async Task ShowCriticalAlarmDialogAsync(Alarm alarm)
    {
        var deviceName = alarm.TagName.Contains('.')
            ? alarm.TagName.Split('.')[0]
            : alarm.TagName;

        var result = await dialogService.ShowCriticalAlarmAsync(
            alarm.Id.Value,
            alarm.Message,
            deviceName,
            alarm.Level.ToString(),
            alarm.RaisedAt,
            $"Tag: {alarm.TagName}");

        if (result == AlarmDialogResult.Acknowledge)
        {
            ScadaLogger.Debug($"用户在弹窗中确认了 Critical 报警: {alarm.Id.Value}");
            await alarmCommandService.AcknowledgeAlarmAsync(alarm.Id, "Operator");
            Log.LogInfo(LogModule.System, $"Critical 报警已确认：{alarm.Id.Value}");
            return;
        }

        if (result == AlarmDialogResult.ViewDetail)
        {
            ScadaLogger.Debug($"用户在弹窗中点击查看报警详情 → AlarmCenter, AlarmId={alarm.Id.Value}");
            await navigationService.NavigateToAsync<AlarmCenterViewModel>("Active");
        }
    }

    [RelayCommand]
    private async Task AcknowledgeGlobalAlarmAsync()
    {
        ScadaLogger.Debug("用户点击全局报警确认按钮 → 跳转 AlarmCenter(Active)");
        await navigationService.NavigateToAsync<AlarmCenterViewModel>("Active");
    }

    [RelayCommand]
    private void ShutdownApplication()
    {
        ScadaLogger.Debug("用户点击关闭应用按钮");
        Log.LogInfo(LogModule.System, "用户从 MainShell 请求关闭应用");
        System.Windows.Application.Current.Shutdown();
    }
}
