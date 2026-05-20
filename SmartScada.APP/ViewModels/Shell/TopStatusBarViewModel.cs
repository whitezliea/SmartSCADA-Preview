using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using SmartScada.App.Messages;
using SmartScada.App.Services.Navigation;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Runtime;
using System.Windows.Threading;

namespace SmartScada.App.ViewModels.Shell;

public sealed partial class TopStatusBarViewModel : ViewModelBase
{
    private readonly ISystemRuntimeService runtimeService;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly INavigationService navigationService;
    private readonly RuntimeOptions runtimeOptions;
    private readonly DispatcherTimer timer;

    [ObservableProperty]
    private int activeAlarmCount;

    [ObservableProperty]
    private int unacknowledgedAlarmCount;

    [ObservableProperty]
    private string currentMode = "Simulation";

    [ObservableProperty]
    private string currentUserName = "Operator";

    [ObservableProperty]
    private DateTime currentTime = DateTime.Now;

    [ObservableProperty]
    private string plcConnectionStatus = "Unknown";

    [ObservableProperty]
    private string visionConnectionStatus = "Unknown";

    [ObservableProperty]
    private string mesConnectionStatus = "Unknown";

    [ObservableProperty]
    private string overallSystemStatus = "Initializing";

    [ObservableProperty]
    private string lineState = "Stopped";

    public TopStatusBarViewModel(
        IMessenger messenger,
        RuntimeOptions runtimeOptions,
        ISystemRuntimeService runtimeService,
        IAlarmQueryService alarmQueryService,
        INavigationService navigationService)
    {
        this.runtimeOptions = runtimeOptions;
        this.runtimeService = runtimeService;
        this.alarmQueryService = alarmQueryService;
        this.navigationService = navigationService;

        Title = "状态栏";
        CurrentMode = runtimeOptions.IsRealPlc ? "RealPlc 真实 PLC 通信" : "Simulation 模拟器演示";
        messenger.Register<AlarmRaisedMessage>(this, (_, m) =>
        {
            ActiveAlarmCount++;
            UnacknowledgedAlarmCount++;
        });

        timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        timer.Tick += async (_, _) => await RefreshStatusAsync();
        timer.Start();

        _ = RefreshStatusAsync();
    }

    [RelayCommand]
    private Task NavigateToAlarmCenterAsync()
    {
        return navigationService.NavigateToAsync<AlarmCenterViewModel>("Active");
    }

    [RelayCommand]
    private Task NavigateToConnectionStatusAsync()
    {
        return navigationService.NavigateToAsync<DeviceMonitorViewModel>();
    }

    private async Task RefreshStatusAsync()
    {
        CurrentTime = DateTime.Now;

        try
        {
            var state = await runtimeService.GetCurrentStateAsync();
            var activeAlarms = await alarmQueryService.GetActiveAlarmsAsync();

            LineState = state.LineStatus;
            PlcConnectionStatus = state.PlcStatus;
            VisionConnectionStatus = state.VisionStatus;
            MesConnectionStatus = state.MesStatus;
            ActiveAlarmCount = activeAlarms.Count;
            UnacknowledgedAlarmCount = activeAlarms.Count;
            OverallSystemStatus = activeAlarms.Count > 0 ? "Warning" : state.LineStatus;
        }
        catch
        {
            OverallSystemStatus = "Error";
            PlcConnectionStatus = "Unknown";
            VisionConnectionStatus = "Unknown";
            MesConnectionStatus = "Unknown";
        }
    }
}
