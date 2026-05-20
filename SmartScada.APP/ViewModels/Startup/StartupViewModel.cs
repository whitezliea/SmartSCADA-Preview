using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Hosting;
using SmartScada.App.Bootstrapper;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Runtime;
using System.Collections.ObjectModel;

namespace SmartScada.App.ViewModels.Startup;

public partial class StartupViewModel : ViewModelBase
{
    private readonly RuntimeHostFactory runtimeHostFactory;
    private readonly Action<IHost> startMainShell;
    private readonly Action exitApplication;
    private int currentStepIndex;

    [ObservableProperty]
    private string selectedRunMode = RuntimeModes.Simulation;

    [ObservableProperty]
    private string configFilePath = "appsettings.json / Simulator";

    [ObservableProperty]
    private string currentStepName = "等待启动";

    [ObservableProperty]
    private int initializationProgress;

    [ObservableProperty]
    private bool isInitializing;

    [ObservableProperty]
    private string? startupErrorMessage;

    public ObservableCollection<InitializationStepViewModel> InitializationSteps { get; } = new();

    public bool CanStart => !IsInitializing;
    public bool CanSelectRealMode => !IsInitializing;
    public bool CanSelectSimulationMode => !IsInitializing;
    public string ConfiguredRunMode => SelectedRunMode;
    public string RunModeDescription =>
        IsRealMode
            ? "本次启动将使用内存运行模式 RealPlc，并加载 config/communication/devices.json 与 tags.json 构建 Communication DI。"
            : "本次启动将使用内存运行模式 Simulation，并使用 appsettings.json 中的 Simulator 配置构建模拟器闭环。";

    public bool IsRealMode
    {
        get => string.Equals(SelectedRunMode, RuntimeModes.RealPlc, StringComparison.OrdinalIgnoreCase);
        set
        {
            if (value)
            {
                SelectedRunMode = RuntimeModes.RealPlc;
            }
        }
    }

    public bool IsSimulationMode
    {
        get => string.Equals(SelectedRunMode, RuntimeModes.Simulation, StringComparison.OrdinalIgnoreCase);
        set
        {
            if (value)
            {
                SelectedRunMode = RuntimeModes.Simulation;
            }
        }
    }

    public event Action? RequestClose;

    public StartupViewModel(
        RuntimeHostFactory runtimeHostFactory,
        Action<IHost> startMainShell,
        Action exitApplication)
    {
        this.runtimeHostFactory = runtimeHostFactory;
        this.startMainShell = startMainShell;
        this.exitApplication = exitApplication;

        Title = "WPF SCADA Demo Platform";
        ResetSteps();
    }

    partial void OnSelectedRunModeChanged(string value)
    {
        ConfigFilePath = IsRealMode
            ? "config/communication/devices.json + config/communication/tags.json"
            : "appsettings.json / Simulator";
        StartupErrorMessage = null;
        OnPropertyChanged(nameof(IsRealMode));
        OnPropertyChanged(nameof(IsSimulationMode));
        OnPropertyChanged(nameof(ConfiguredRunMode));
        OnPropertyChanged(nameof(RunModeDescription));
        ResetSteps();
    }

    partial void OnIsInitializingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanSelectRealMode));
        OnPropertyChanged(nameof(CanSelectSimulationMode));
        StartSystemCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartSystemAsync()
    {
        StartupErrorMessage = null;
        InitializationProgress = 0;
        currentStepIndex = 0;
        ResetSteps();

        IHost? host = null;

        try
        {
            IsInitializing = true;
            var selection = CreateSelection();
            host = await runtimeHostFactory.BuildAsync(selection, ApplyProgressAsync);

            CurrentStepName = "初始化完成";
            startMainShell(host);
            host = null;
            RequestClose?.Invoke();
        }
        catch (Exception ex)
        {
            await FailCurrentStepAsync(ex);
            StartupErrorMessage = $"启动系统失败：{ex.Message}";
        }
        finally
        {
            if (host is not null)
            {
                await host.StopAsync();
                host.Dispose();
            }

            IsInitializing = false;
        }
    }

    [RelayCommand]
    private void ExitApplication()
    {
        exitApplication();
    }

    [RelayCommand]
    private void SelectConfigFile()
    {
        ConfigFilePath = IsRealMode
            ? "config/communication/devices.json + config/communication/tags.json"
            : "appsettings.json / Simulator";
        StartupErrorMessage = IsRealMode
            ? "已选择 Communication 最新配置包。本次启动会在内存中使用 RealPlc 模式。"
            : "已选择 Simulation 配置。本次启动会在内存中使用 Simulation 模式。";
    }

    private StartupRuntimeSelection CreateSelection()
    {
        return new StartupRuntimeSelection
        {
            Mode = IsRealMode ? RuntimeModes.RealPlc : RuntimeModes.Simulation,
            DisplayName = IsRealMode ? "Communication 真实设备配置" : "模拟器演示配置",
            BaseConfigurationPath = "appsettings.json",
            CommunicationDevicesPath = "config/communication/devices.json",
            CommunicationTagsPath = "config/communication/tags.json",
            SelectedAt = DateTimeOffset.Now
        };
    }

    private async Task ApplyProgressAsync(StartupProgressUpdate update)
    {
        currentStepIndex = Math.Clamp(update.StepIndex, 0, InitializationSteps.Count - 1);
        var step = InitializationSteps[currentStepIndex];
        CurrentStepName = update.StepName;
        step.Name = update.StepName;
        step.Status = "Running";
        step.StatusText = "○";
        await Task.Delay(80);
        step.Status = "Completed";
        step.StatusText = "✓";
        InitializationProgress = update.Progress;
    }

    private async Task FailCurrentStepAsync(Exception ex)
    {
        if (InitializationSteps.Count == 0)
            return;

        var step = InitializationSteps[Math.Clamp(currentStepIndex, 0, InitializationSteps.Count - 1)];
        CurrentStepName = step.Name;
        step.Status = "Failed";
        step.StatusText = "×";
        await Task.Delay(80);
    }

    private void ResetSteps()
    {
        InitializationSteps.Clear();
        if (IsRealMode)
        {
            InitializationSteps.Add(new InitializationStepViewModel("读取基础配置 appsettings.json"));
            InitializationSteps.Add(new InitializationStepViewModel("读取真实通信配置 devices.json / tags.json"));
            InitializationSteps.Add(new InitializationStepViewModel("创建内存运行模式 RealPlc"));
            InitializationSteps.Add(new InitializationStepViewModel("构建 Communication DI 容器"));
            InitializationSteps.Add(new InitializationStepViewModel("验证 Communication 关键服务"));
            InitializationSteps.Add(new InitializationStepViewModel("初始化数据库和日志"));
            InitializationSteps.Add(new InitializationStepViewModel("启动历史订阅与 MES 队列"));
            InitializationSteps.Add(new InitializationStepViewModel("启动真实通信运行时"));
            InitializationSteps.Add(new InitializationStepViewModel("读取通信健康状态"));
            InitializationSteps.Add(new InitializationStepViewModel("读取系统状态"));
            InitializationSteps.Add(new InitializationStepViewModel("进入主界面"));
            return;
        }

        InitializationSteps.Add(new InitializationStepViewModel("读取基础配置 appsettings.json"));
        InitializationSteps.Add(new InitializationStepViewModel("创建内存运行模式 Simulation"));
        InitializationSteps.Add(new InitializationStepViewModel("构建 Simulation DI 容器"));
        InitializationSteps.Add(new InitializationStepViewModel("验证 Simulator 关键服务"));
        InitializationSteps.Add(new InitializationStepViewModel("初始化数据库和日志"));
        InitializationSteps.Add(new InitializationStepViewModel("启动历史订阅与 MES 队列"));
        InitializationSteps.Add(new InitializationStepViewModel("读取系统状态"));
        InitializationSteps.Add(new InitializationStepViewModel("进入主界面"));
    }
}

public partial class InitializationStepViewModel : ObservableObject
{
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string status = "Pending";

    [ObservableProperty]
    private string statusText = "○";

    public InitializationStepViewModel(string name)
    {
        this.name = name;
    }
}
