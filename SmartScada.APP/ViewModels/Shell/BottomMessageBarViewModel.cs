using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using SmartScada.App.Messages;
using SmartScada.App.Models.Presentation;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Runtime;
using System.Windows.Threading;

namespace SmartScada.App.ViewModels.Shell;

public sealed partial class BottomMessageBarViewModel : ViewModelBase
{
    private readonly IAlarmQueryService alarmQueryService;
    private readonly ISystemRuntimeService runtimeService;
    private readonly DispatcherTimer timer;

    [ObservableProperty]
    private string statusText = "就绪";

    [ObservableProperty]
    private string lastMessage = string.Empty;

    [ObservableProperty]
    private string latestAlarmMessage = "最近报警：无";

    [ObservableProperty]
    private string latestOperationMessage = "最近操作：系统启动";

    [ObservableProperty]
    private string backgroundTaskMessage = "后台任务：空闲";

    [ObservableProperty]
    private string communicationSummary = "通信状态：等待刷新";

    [ObservableProperty]
    private string currentMessageLevel = "Info";

    public ObservableCollection<ToastMessage> RecentMessages { get; } = new();

    public BottomMessageBarViewModel(
        IMessenger messenger,
        IAlarmQueryService alarmQueryService,
        ISystemRuntimeService runtimeService)
    {
        this.alarmQueryService = alarmQueryService;
        this.runtimeService = runtimeService;

        Title = "消息栏";
        messenger.Register<SystemStateChangedMessage>(this, (_, m) =>
        {
            StatusText = m.Value;
            LastMessage = m.Value;
            LatestOperationMessage = $"最近操作：{m.Value}";
            CurrentMessageLevel = "Info";
        });
        messenger.Register<MesUploadStatusChangedMessage>(this, (_, m) =>
        {
            StatusText = m.Value;
            LastMessage = m.Value;
            BackgroundTaskMessage = $"后台任务：{m.Value}";
            CurrentMessageLevel = m.Value.Contains("失败", StringComparison.OrdinalIgnoreCase) ? "Error" : "Info";
        });

        timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        timer.Tick += async (_, _) => await RefreshAsync();
        timer.Start();

        _ = RefreshAsync();
    }

    public override async Task RefreshAsync()
    {
        try
        {
            var alarms = await alarmQueryService.GetActiveAlarmsAsync();
            var state = await runtimeService.GetCurrentStateAsync();

            LatestAlarmMessage = alarms.FirstOrDefault()?.Message is { Length: > 0 } latest
                ? $"最近报警：{latest}"
                : "最近报警：无";

            CommunicationSummary = $"通信状态：PLC {state.PlcStatus} | Vision {state.VisionStatus} | MES {state.MesStatus} | 轮询周期 500ms";
            StatusText = state.LineStatus;
            CurrentMessageLevel = alarms.Count > 0 ? "Warning" : "Info";
        }
        catch
        {
            CommunicationSummary = "通信状态：刷新失败";
            CurrentMessageLevel = "Error";
        }
    }
}
