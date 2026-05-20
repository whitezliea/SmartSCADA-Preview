using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Navigation;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Dashboard;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.App.ViewModels.Pages.History;
using SmartScada.App.ViewModels.Pages.Logs;
using SmartScada.App.ViewModels.Pages.Mes;
using SmartScada.App.ViewModels.Pages.Settings;
using SmartScada.App.ViewModels.Pages.Simulator;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.App.ViewModels.Pages.Vision;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Runtime;

namespace SmartScada.App.ViewModels.Shell;

public partial class NavigationBarViewModel : ViewModelBase
{
    private readonly INavigationService navigationService;
    private readonly RuntimeOptions runtimeOptions;

    public ObservableCollection<NavigationItemViewModel> Items { get; } = new();

    [ObservableProperty]
    private NavigationItemViewModel? selectedItem;

    public NavigationBarViewModel(
        INavigationService navigationService,
        RuntimeOptions runtimeOptions)
    {
        this.navigationService = navigationService;
        this.runtimeOptions = runtimeOptions;

        Items.Add(new NavigationItemViewModel("Dashboard", "总览", "Home"));
        Items.Add(new NavigationItemViewModel("Devices", "设备监控", "Cpu"));
        Items.Add(new NavigationItemViewModel("Tags", "Tag 监控", "Database"));
        Items.Add(new NavigationItemViewModel("Alarms", "报警中心", "Warning"));
        Items.Add(new NavigationItemViewModel("Vision", "视觉系统", "Camera"));
        Items.Add(new NavigationItemViewModel("MES", "MES 集成", "Cloud"));
        Items.Add(new NavigationItemViewModel("History", "趋势历史", "Chart"));
        Items.Add(new NavigationItemViewModel("Logs", "日志中心", "File"));
        if (runtimeOptions.IsSimulation)
            Items.Add(new NavigationItemViewModel("Simulator", "模拟器", "Gamepad"));

        Items.Add(new NavigationItemViewModel("Settings", "系统设置", "Settings"));

        SelectedItem = Items.FirstOrDefault();
        if (SelectedItem is not null)
        {
            SelectedItem.IsSelected = true;
        }
    }

    /*
     * 绑定链条： Mouse Click -> MouseBinding -> RelativeSource 找到 ListBox -> 获取 ListBox.DataContext (NavigationBarViewModel) -> 调用 NavigateCommand -> 传入 CommandParameter (当前 NavigationItemViewModel) -> 执行 C# 中的 NavigateAsync 方法。
     */
    [RelayCommand]
    private async Task NavigateAsync(NavigationItemViewModel item)
    {
        ScadaLogger.Debug($"导航栏点击: {item.DisplayName} ({item.Key})");

        // 统一维护选中状态
        foreach (var navItem in Items)
        {
            navItem.IsSelected = false;
        }

        item.IsSelected = true;
        SelectedItem = item;

        switch (item.Key)
        {
            case "Dashboard":
                await navigationService.NavigateToAsync<DashboardViewModel>();
                break;

            case "Devices":
                await navigationService.NavigateToAsync<DeviceMonitorViewModel>();
                break;

            case "Tags":
                await navigationService.NavigateToAsync<TagMonitorViewModel>();
                break;

            case "Alarms":
                await navigationService.NavigateToAsync<AlarmCenterViewModel>();
                break;

            case "Vision":
                await navigationService.NavigateToAsync<VisionViewModel>();
                break;

            case "MES":
                await navigationService.NavigateToAsync<MesIntegrationViewModel>();
                break;

            case "History":
                await navigationService.NavigateToAsync<TrendHistoryViewModel>();
                break;

            case "Logs":
                await navigationService.NavigateToAsync<LogsViewModel>();
                break;

            case "Simulator":
                if (runtimeOptions.IsRealPlc)
                    break;

                await navigationService.NavigateToAsync<SimulatorViewModel>();
                break;

            case "Settings":
                await navigationService.NavigateToAsync<SettingsShellViewModel>();
                break;
            
            default:
                break;
        }
    }
}
