using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Logs;

namespace SmartScada.App.ViewModels.Pages.Alarms;

public partial class AlarmCenterViewModel : PageViewModelBase
{
    private readonly IAlarmQueryService alarmQueryService;
    private readonly IAlarmCommandService alarmCommandService;
    private readonly IMesApplicationService mesService;
    private readonly INavigationService navigationService;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;
    private readonly DispatcherTimer refreshTimer;
    private string? pendingAlarmKey;

    public override string PageKey => "Alarms";

    public ObservableCollection<AlarmItemViewModel> CurrentAlarms { get; } = new();
    public ObservableCollection<AlarmItemViewModel> HistoryAlarms { get; } = new();
    public ObservableCollection<AlarmItemViewModel> AllAlarms { get; } = new();
    public ICollectionView FilteredAlarms { get; }

    public ObservableCollection<string> Tabs { get; } = new() { "当前报警", "历史报警" };
    public ObservableCollection<string> LevelFilters { get; } = new() { "All", "Info", "Warning", "Critical", "Emergency" };
    public ObservableCollection<string> StatusFilters { get; } = new() { "All", "Active", "Acknowledged", "Cleared", "Suppressed" };
    public ObservableCollection<string> DeviceFilters { get; } = new() { "All" };
    public ObservableCollection<string> TimeRangeFilters { get; } = new() { "Today", "LastHour", "All" };

    [ObservableProperty]
    private AlarmItemViewModel? selectedAlarm;

    [ObservableProperty]
    private AlarmSummaryViewModel? summary = new();

    [ObservableProperty]
    private string selectedTab = "当前报警";

    [ObservableProperty]
    private string levelFilter = "All";

    [ObservableProperty]
    private string statusFilter = "All";

    [ObservableProperty]
    private string deviceFilter = "All";

    [ObservableProperty]
    private string timeRangeFilter = "Today";

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcknowledgeAlarmCommand))]
    private bool canAcknowledge;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UploadAlarmToMesCommand))]
    private bool canUploadToMes;

    [ObservableProperty]
    private string operationMessage = string.Empty;

    public AlarmCenterViewModel(
        IAlarmQueryService alarmQueryService,
        IAlarmCommandService alarmCommandService,
        IMesApplicationService mesService,
        INavigationService navigationService,
        IDialogService dialogService,
        IToastService toastService,
        IAppRuntimeLogService logService)
    {
        this.alarmQueryService = alarmQueryService;
        this.alarmCommandService = alarmCommandService;
        this.mesService = mesService;
        this.navigationService = navigationService;
        this.dialogService = dialogService;
        this.toastService = toastService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "AlarmCenterViewModel 构造完成");

        Title = "报警中心";

        FilteredAlarms = CollectionViewSource.GetDefaultView(AllAlarms);
        FilteredAlarms.Filter = FilterAlarm;

        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        refreshTimer.Tick += async (_, _) => await RefreshAlarmsSilentlyAsync();
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        pendingAlarmKey = parameter as string;
        ScadaLogger.Debug($"AlarmCenter(报警中心) 页面初始化, 导航参数 AlarmKey={pendingAlarmKey ?? "无"}, 启动2秒定时刷新");
        if (pendingAlarmKey == "Active")
        {
            ScadaLogger.Debug("AlarmCenter: 导航参数为 Active，切换到当前报警Tab + Active 状态筛选");
            SelectedTab = "当前报警";
            StatusFilter = "Active";
        }

        await LoadAlarmsAsync();
        refreshTimer.Start();
    }

    public override async Task RefreshAsync()
    {
        ScadaLogger.Debug("AlarmCenter: 手动刷新页面");
        await LoadAlarmsAsync();
    }

    public override Task OnNavigatedFromAsync()
    {
        ScadaLogger.Debug("AlarmCenter: 离开页面，停止定时刷新");
        refreshTimer.Stop();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RefreshAlarmsAsync()
    {
        ScadaLogger.Debug("AlarmCenter: 用户点击【刷新报警】按钮");
        await LoadAlarmsAsync();
        toastService.ShowInfo("报警已刷新");
    }

    [RelayCommand]
    private void ShowCurrentAlarms()
    {
        ScadaLogger.Debug("AlarmCenter: 用户切换到【当前报警】Tab");
        SelectedTab = "当前报警";
        StatusFilter = "All";
        FilteredAlarms.Refresh();
    }

    [RelayCommand]
    private void ShowHistoryAlarms()
    {
        ScadaLogger.Debug("AlarmCenter: 用户切换到【历史报警】Tab");
        SelectedTab = "历史报警";
        StatusFilter = "Cleared";
        FilteredAlarms.Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanAcknowledge))]
    private async Task AcknowledgeAlarmAsync()
    {
        if (SelectedAlarm is null)
        {
            return;
        }

        ScadaLogger.Debug($"AlarmCenter: 用户点击【确认报警】→ {SelectedAlarm.AlarmId}");

        var confirmed = await dialogService.ConfirmAsync(
            "确认报警",
            $"确认报警 {SelectedAlarm.AlarmName} 吗？");

        if (!confirmed)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await alarmCommandService.AcknowledgeAlarmAsync(
                new AlarmId(SelectedAlarm.AlarmId),
                "Operator");

            if (result.IsFailure)
            {
                OperationMessage = result.Error ?? "确认报警失败";
                toastService.ShowError(OperationMessage);
                return;
            }

            Log.LogInfo(LogModule.Command, $"报警确认成功: {SelectedAlarm.AlarmId}");
            OperationMessage = $"报警已确认：{SelectedAlarm.AlarmName}";
            toastService.ShowSuccess("报警已确认");
            pendingAlarmKey = SelectedAlarm.AlarmId;
            await LoadAlarmsAsync();
        }, "正在确认报警...");
    }

    [RelayCommand]
    private Task NavigateToDeviceAsync()
    {
        ScadaLogger.Debug($"AlarmCenter: 点击【查看设备】→ DeviceMonitor, DeviceName={SelectedAlarm?.DeviceName}");
        return SelectedAlarm is null
            ? Task.CompletedTask
            : navigationService.NavigateToAsync<DeviceMonitorViewModel>(SelectedAlarm.DeviceName);
    }

    [RelayCommand]
    private Task NavigateToTagAsync()
    {
        ScadaLogger.Debug($"AlarmCenter: 点击【查看 Tag】→ TagMonitor, TagName={SelectedAlarm?.TagName}");
        return SelectedAlarm is null
            ? Task.CompletedTask
            : navigationService.NavigateToAsync<TagMonitorViewModel>(SelectedAlarm.TagName);
    }

    [RelayCommand(CanExecute = nameof(CanUploadToMes))]
    private async Task UploadAlarmToMesAsync()
    {
        if (SelectedAlarm is null)
        {
            return;
        }

        ScadaLogger.Debug($"AlarmCenter: 用户点击【上传 MES】→ {SelectedAlarm.AlarmId}");
        await RunBusyAsync(async () =>
        {
            var result = await mesService.UploadAlarmEventAsync(SelectedAlarm.AlarmId);
            OperationMessage = result.IsSuccess
                ? $"报警已上传 MES：{SelectedAlarm.AlarmName}"
                : result.Error ?? "报警上传 MES 失败";

            if (result.IsSuccess)
            {
                toastService.ShowSuccess("报警已上传 MES");
                Log.LogInfo(LogModule.Command, $"报警 MES 上传成功: {SelectedAlarm.AlarmId}");
            }
            else
            {
                toastService.ShowError(OperationMessage);
            }
        }, "正在上传报警到 MES...");
    }

    [RelayCommand]
    private Task ExportAlarmHistoryAsync()
    {
        ScadaLogger.Debug("AlarmCenter: 用户点击【导出历史】按钮(占位)");
        OperationMessage = "历史报警导出为 MVP 占位功能，后续接入 CSV/Excel。";
        toastService.ShowInfo("导出历史为占位功能");
        Log.LogInfo(LogModule.Command, "报警历史导出占位触发");
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void ClearFilters()
    {
        ScadaLogger.Debug("AlarmCenter: 用户点击【清除筛选】按钮");
        LevelFilter = "All";
        StatusFilter = "All";
        DeviceFilter = "All";
        TimeRangeFilter = "Today";
        SearchText = string.Empty;
        FilteredAlarms.Refresh();
    }

    private async Task LoadAlarmsAsync()
    {
        await RunBusyAsync(RefreshAlarmCollectionsAsync, "正在加载报警列表...");
    }

    private async Task RefreshAlarmsSilentlyAsync()
    {
        if (IsBusy)
        {
            return;
        }

        await RefreshAlarmCollectionsAsync();
    }

    private async Task RefreshAlarmCollectionsAsync()
    {
        var selectedKey = pendingAlarmKey ?? SelectedAlarm?.AlarmId;
        var alarms = await alarmQueryService.GetAllAlarmsAsync();

        CurrentAlarms.Clear();
        HistoryAlarms.Clear();
        AllAlarms.Clear();

        foreach (var item in alarms.Select(a => new AlarmItemViewModel(a)))
        {
            if (item.Status == AlarmStatus.Cleared.ToString())
            {
                HistoryAlarms.Add(item);
            }
            else
            {
                CurrentAlarms.Add(item);
            }

            AllAlarms.Add(item);
        }

        RefreshDeviceFilters();
        RefreshSummary();
        FilteredAlarms.Refresh();

        if (!string.IsNullOrWhiteSpace(selectedKey))
        {
            SelectedAlarm = AllAlarms.FirstOrDefault(x => x.AlarmId == selectedKey)
                ?? AllAlarms.FirstOrDefault(x => x.TagName.Equals(selectedKey, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(pendingAlarmKey) && pendingAlarmKey != "Active")
        {
            SearchText = pendingAlarmKey.Contains('.') ? pendingAlarmKey : SearchText;
            FilteredAlarms.Refresh();
        }

        pendingAlarmKey = null;
        UpdateCommandStates();
    }

    private void RefreshDeviceFilters()
    {
        var current = DeviceFilter;
        DeviceFilters.Clear();
        DeviceFilters.Add("All");

        foreach (var device in AllAlarms.Select(a => a.DeviceName).Distinct().OrderBy(x => x))
        {
            DeviceFilters.Add(device);
        }

        DeviceFilter = DeviceFilters.Contains(current) ? current : "All";
    }

    private void RefreshSummary()
    {
        Summary = new AlarmSummaryViewModel
        {
            ActiveCount = CurrentAlarms.Count(x => x.Status == AlarmStatus.Active.ToString()),
            AcknowledgedCount = CurrentAlarms.Count(x => x.Status == AlarmStatus.Acknowledged.ToString()),
            CriticalCount = CurrentAlarms.Count(x => x.Level is "Critical" or "Emergency"),
            WarningCount = CurrentAlarms.Count(x => x.Level == "Warning"),
            InfoCount = CurrentAlarms.Count(x => x.Level == "Info")
        };
    }

    partial void OnSelectedAlarmChanged(AlarmItemViewModel? value)
    {
        ScadaLogger.Debug($"AlarmCenter: 选中报警变化 → {value?.AlarmId ?? "null"}");
        UpdateCommandStates();
    }

    partial void OnSelectedTabChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: Tab 切换 → {value}");
        FilteredAlarms.Refresh();
    }
    partial void OnLevelFilterChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: 级别筛选 → {value}");
        FilteredAlarms.Refresh();
    }
    partial void OnStatusFilterChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: 状态筛选 → {value}");
        FilteredAlarms.Refresh();
    }
    partial void OnDeviceFilterChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: 设备筛选 → {value}");
        FilteredAlarms.Refresh();
    }
    partial void OnTimeRangeFilterChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: 时间范围筛选 → {value}");
        FilteredAlarms.Refresh();
    }
    partial void OnSearchTextChanged(string value)
    {
        ScadaLogger.Debug($"AlarmCenter: 搜索文本变化 → \"{value}\"");
        FilteredAlarms.Refresh();
    }

    private void UpdateCommandStates()
    {
        CanAcknowledge = SelectedAlarm?.Status == AlarmStatus.Active.ToString();
        CanUploadToMes = SelectedAlarm is not null;
    }

    private bool FilterAlarm(object obj)
    {
        if (obj is not AlarmItemViewModel alarm)
        {
            return false;
        }

        var matchesTab = SelectedTab == "历史报警"
            ? alarm.Status == AlarmStatus.Cleared.ToString()
            : alarm.Status != AlarmStatus.Cleared.ToString();

        var matchesLevel = LevelFilter == "All" || alarm.Level == LevelFilter;
        var matchesStatus = StatusFilter == "All" || alarm.Status == StatusFilter;
        var matchesDevice = DeviceFilter == "All" || alarm.DeviceName == DeviceFilter;
        var matchesSearch = string.IsNullOrWhiteSpace(SearchText)
            || alarm.AlarmName.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || alarm.Message.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || alarm.TagName.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
        var matchesTime = TimeRangeFilter switch
        {
            "LastHour" => alarm.RaisedAt >= DateTime.Now.AddHours(-1),
            "Today" => alarm.RaisedAt.Date == DateTime.Today,
            _ => true
        };

        return matchesTab && matchesLevel && matchesStatus && matchesDevice && matchesSearch && matchesTime;
    }
}
