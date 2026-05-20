using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Logs;
using System.Collections.ObjectModel;

namespace SmartScada.App.ViewModels.Pages.Devices;

public partial class DeviceMonitorViewModel : PageViewModelBase
{
    private readonly IDeviceQueryService deviceQueryService;
    private readonly IDeviceCommandService deviceCommandService;
    private readonly ITagQueryService tagQueryService;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly INavigationService navigationService;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;
    private string? pendingSelectDeviceName;

    public override string PageKey => "Devices";

    // ========== 设备列表 ==========

    public ObservableCollection<DeviceListItemViewModel> Devices { get; } = new();

    public IEnumerable<DeviceListItemViewModel> FilteredDevices =>
        Devices.Where(d =>
            (string.IsNullOrWhiteSpace(SearchText) ||
             d.DeviceName.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) &&
            (SelectedTypeFilter is "All" or "全部" || d.DeviceType == SelectedTypeFilter) &&
            (SelectedStatusFilter is "All" or "全部" || d.Status == SelectedStatusFilter));

    [ObservableProperty]
    private DeviceListItemViewModel? selectedDevice;

    [ObservableProperty]
    private string searchText = string.Empty;

    // ========== 筛选下拉 ==========

    public ObservableCollection<string> TypeFilters { get; } = new()
    {
        "All", "PLC", "Conveyor", "Vision", "Robot", "IO", "MES", "Other"
    };

    public ObservableCollection<string> StatusFilters { get; } = new()
    {
        "All", "Running", "Idle", "Home", "Fault", "Offline", "Online", "Maintenance"
    };

    [ObservableProperty]
    private string selectedTypeFilter = "All";

    [ObservableProperty]
    private string selectedStatusFilter = "All";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartDeviceCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopDeviceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetDeviceCommand))]
    [NotifyCanExecuteChangedFor(nameof(HomeDeviceCommand))]
    private bool isCommandExecuting;

    [ObservableProperty]
    private string commandExecutionMessage = string.Empty;

    // ========== 子 ViewModel ==========

    public DeviceDetailViewModel DeviceDetail { get; }
    public DeviceCommandViewModel DeviceCommands { get; }

    // ========== 构造函数 ==========

    public DeviceMonitorViewModel(
        IDeviceQueryService deviceQueryService,
        IDeviceCommandService deviceCommandService,
        ITagQueryService tagQueryService,
        IAlarmQueryService alarmQueryService,
        INavigationService navigationService,
        IDialogService dialogService,
        IToastService toastService,
        IAppRuntimeLogService logService)
    {
        this.deviceQueryService = deviceQueryService;
        this.deviceCommandService = deviceCommandService;
        this.tagQueryService = tagQueryService;
        this.alarmQueryService = alarmQueryService;
        this.navigationService = navigationService;
        this.dialogService = dialogService;
        this.toastService = toastService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "DeviceMonitorViewModel 构造完成");

        Title = "设备监控";

        DeviceDetail = new DeviceDetailViewModel();
        DeviceCommands = new DeviceCommandViewModel(deviceCommandService);
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        pendingSelectDeviceName = parameter as string;
        ScadaLogger.Debug($"DeviceMonitor(设备监控) 页面初始化, 导航参数 DeviceName={pendingSelectDeviceName ?? "无"}");
        await LoadDevicesAsync();
    }

    public override async Task RefreshAsync()
    {
        await LoadDevicesAsync();
    }

    private async Task LoadDevicesAsync()
    {
        await RunBusyAsync(async () =>
        {
            var devices = await deviceQueryService.GetAllDevicesAsync();

            Devices.Clear();

            foreach (var device in devices)
            {
                Devices.Add(new DeviceListItemViewModel(device));
            }

            OnPropertyChanged(nameof(FilteredDevices));

            SelectedDevice = !string.IsNullOrWhiteSpace(pendingSelectDeviceName)
                ? Devices.FirstOrDefault(d => d.DeviceName.Equals(pendingSelectDeviceName, StringComparison.OrdinalIgnoreCase))
                : SelectedDevice is not null
                    ? Devices.FirstOrDefault(d => d.Id == SelectedDevice.Id) ?? Devices.FirstOrDefault()
                    : Devices.FirstOrDefault();

            pendingSelectDeviceName = null;
        }, "正在加载设备列表...");
    }

    // ========== 选中设备 → 加载详情 ==========

    partial void OnSelectedDeviceChanged(DeviceListItemViewModel? value)
    {
        ScadaLogger.Debug($"DeviceMonitor: 选中设备变化 → {value?.DeviceName ?? "null"}");
        if (value is not null)
        {
            _ = LoadDeviceDetailAsync(value);
        }

        StartDeviceCommand.NotifyCanExecuteChanged();
        StopDeviceCommand.NotifyCanExecuteChanged();
        ResetDeviceCommand.NotifyCanExecuteChanged();
        HomeDeviceCommand.NotifyCanExecuteChanged();
    }

    partial void OnSearchTextChanged(string value)
    {
        ScadaLogger.Debug($"DeviceMonitor: 搜索文本变化 → \"{value}\"");
        OnPropertyChanged(nameof(FilteredDevices));
    }

    partial void OnSelectedTypeFilterChanged(string value)
    {
        ScadaLogger.Debug($"DeviceMonitor: 设备类型筛选 → {value}");
        OnPropertyChanged(nameof(FilteredDevices));
    }

    partial void OnSelectedStatusFilterChanged(string value)
    {
        ScadaLogger.Debug($"DeviceMonitor: 设备状态筛选 → {value}");
        OnPropertyChanged(nameof(FilteredDevices));
    }

    private async Task LoadDeviceDetailAsync(DeviceListItemViewModel item)
    {
        await RunBusyAsync(async () =>
        {
            // 设备详情
            var deviceId = new DeviceId(item.Id);
            var device = await deviceQueryService.GetDeviceAsync(deviceId);
            if (device is not null)
            {
                DeviceDetail.LoadFromDevice(device);
            }

            // 关联 Tag（按设备名前缀匹配）
            var allTags = await tagQueryService.GetAllTagsAsync();
            DeviceDetail.AssociatedTags.Clear();
            foreach (var tag in allTags.Where(t => t.Name.StartsWith(item.DeviceName + ".")))
            {
                DeviceDetail.AssociatedTags.Add(new TagItemViewModel(tag));
            }

            // 关联报警
            var allAlarms = await alarmQueryService.GetAllAlarmsAsync();
            DeviceDetail.AssociatedAlarms.Clear();
            foreach (var alarm in allAlarms.Where(a => a.TagName.StartsWith(item.DeviceName + ".")))
            {
                DeviceDetail.AssociatedAlarms.Add(new AlarmItemViewModel(alarm));
            }

            // 绑定设备到命令 VM
            DeviceCommands.SetDevice(deviceId);
            StartDeviceCommand.NotifyCanExecuteChanged();
            StopDeviceCommand.NotifyCanExecuteChanged();
            ResetDeviceCommand.NotifyCanExecuteChanged();
            HomeDeviceCommand.NotifyCanExecuteChanged();
        }, "正在加载设备详情...");
    }

    [RelayCommand]
    private async Task RefreshDevicesAsync()
    {
        ScadaLogger.Debug("DeviceMonitor: 用户点击【刷新设备】按钮");
        await LoadDevicesAsync();
    }

    [RelayCommand]
    private void SelectDevice(DeviceListItemViewModel? item)
    {
        if (item is not null)
        {
            ScadaLogger.Debug($"DeviceMonitor: 用户在列表中点击选中设备 → {item.DeviceName}");
            SelectedDevice = item;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteDeviceCommand))]
    private Task StartDeviceAsync()
    {
        ScadaLogger.Debug($"DeviceMonitor: 用户点击【启动】设备 → {SelectedDevice?.DeviceName}");
        return SendDeviceCommandAsync("Start", "启动");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteDeviceCommand))]
    private Task StopDeviceAsync()
    {
        ScadaLogger.Debug($"DeviceMonitor: 用户点击【停止】设备 → {SelectedDevice?.DeviceName}");
        return SendDeviceCommandAsync("Stop", "停止");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteDeviceCommand))]
    private Task ResetDeviceAsync()
    {
        ScadaLogger.Debug($"DeviceMonitor: 用户点击【复位】设备 → {SelectedDevice?.DeviceName}");
        return SendDeviceCommandAsync("Reset", "复位");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteDeviceCommand))]
    private Task HomeDeviceAsync()
    {
        ScadaLogger.Debug($"DeviceMonitor: 用户点击【回原点】设备 → {SelectedDevice?.DeviceName}");
        return SendDeviceCommandAsync("Home", "回原点");
    }

    [RelayCommand]
    private Task NavigateToTagAsync(TagItemViewModel? tag)
    {
        ScadaLogger.Debug($"DeviceMonitor: 点击关联 Tag → TagMonitor, TagName={tag?.TagName}");
        return navigationService.NavigateToAsync<TagMonitorViewModel>(tag?.TagName);
    }

    [RelayCommand]
    private Task NavigateToAlarmAsync(AlarmItemViewModel? alarm)
    {
        ScadaLogger.Debug($"DeviceMonitor: 点击关联报警 → AlarmCenter, AlarmId={alarm?.AlarmId}");
        return navigationService.NavigateToAsync<AlarmCenterViewModel>(alarm?.AlarmId);
    }

    private bool CanExecuteDeviceCommand()
    {
        return !IsCommandExecuting
            && SelectedDevice is not null
            && string.Equals(DeviceDetail.ConnectionStatus, "Connected", StringComparison.OrdinalIgnoreCase);
    }

    private async Task SendDeviceCommandAsync(string commandName, string displayName)
    {
        if (SelectedDevice is null)
        {
            toastService.ShowWarning("请先选择设备");
            return;
        }

        if (!string.Equals(DeviceDetail.ConnectionStatus, "Connected", StringComparison.OrdinalIgnoreCase))
        {
            toastService.ShowError("设备未连接，不能发送命令");
            return;
        }

        var confirmed = await dialogService.ConfirmAsync(
            $"{displayName}设备",
            $"确认对 {SelectedDevice.DeviceName} 执行 {displayName} 命令吗？");

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsCommandExecuting = true;
            CommandExecutionMessage = $"正在发送 {displayName} 命令...";

            await RunBusyAsync(async () =>
            {
                var result = await deviceCommandService.SendCommandAsync(
                    new DeviceId(SelectedDevice.Id),
                    new DeviceCommand(commandName));

                if (result.IsFailure)
                {
                    SetError(result.Error ?? $"{displayName}命令执行失败");
                    toastService.ShowError(ErrorMessage ?? $"{displayName}命令执行失败");
                    return;
                }

                Log.LogInfo(LogModule.Command, $"设备命令执行成功: {SelectedDevice.DeviceName} -> {commandName}");
                toastService.ShowSuccess($"{SelectedDevice.DeviceName} {displayName}成功");
                CommandExecutionMessage = $"{SelectedDevice.DeviceName} {displayName}成功";
                pendingSelectDeviceName = SelectedDevice.DeviceName;
                await LoadDevicesAsync();
            }, CommandExecutionMessage);
        }
        finally
        {
            IsCommandExecuting = false;
        }
    }
}
