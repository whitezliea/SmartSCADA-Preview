using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Domain.Logs;
using System.Collections.ObjectModel;

namespace SmartScada.App.ViewModels.Pages.Settings;

public partial class SettingsShellViewModel : PageViewModelBase
{
    private bool isLoadingDeviceDraft;
    private readonly RuntimeOptions runtimeOptions;
    private readonly ICommunicationConfigQueryService communicationConfigQueryService;
    private readonly ICommunicationConfigManagementService communicationConfigManagementService;
    private readonly ICommunicationDeviceTestService communicationDeviceTestService;
    private readonly ISimulatorConnectionControlService simulatorConnectionControlService;
    private IReadOnlyList<CommunicationTagConfigDto> allCommunicationTags = Array.Empty<CommunicationTagConfigDto>();

    public override string PageKey => "Settings";

    [ObservableProperty]
    private SettingsMenuItemViewModel? selectedMenuItem;

    [ObservableProperty]
    private CommunicationSettingsViewModel communicationSettings = new();

    [ObservableProperty]
    private CommunicationDeviceSettingsItemViewModel? selectedCommunicationDevice;

    [ObservableProperty]
    private TagSettingsViewModel tagSettings = new();

    [ObservableProperty]
    private AlarmSettingsViewModel alarmSettings = new();

    [ObservableProperty]
    private VisionSettingsViewModel visionSettings = new();

    [ObservableProperty]
    private MesSettingsViewModel mesSettings = new();

    [ObservableProperty]
    private LogSettingsViewModel logSettings = new();

    [ObservableProperty]
    private UserSettingsViewModel userSettings = new();

    [ObservableProperty]
    private AboutSettingsViewModel aboutSettings = new();

    public ObservableCollection<SettingsMenuItemViewModel> MenuItems { get; } = new();
    public ObservableCollection<CommunicationDeviceSettingsItemViewModel> CommunicationDevices { get; } = new();
    public ObservableCollection<CommunicationTagPreviewItemViewModel> CommunicationTagPreviews { get; } = new();
    public ObservableCollection<string> CommunicationValidationMessages { get; } = new();

    public bool IsCommunicationSelected => SelectedMenuItem?.Key == "Communication";
    public bool IsTagSelected => SelectedMenuItem?.Key == "Tag";
    public bool IsAlarmSelected => SelectedMenuItem?.Key == "Alarm";
    public bool IsVisionSelected => SelectedMenuItem?.Key == "Vision";
    public bool IsMesSelected => SelectedMenuItem?.Key == "Mes";
    public bool IsLogSelected => SelectedMenuItem?.Key == "Log";
    public bool IsUserSelected => SelectedMenuItem?.Key == "User";
    public bool IsAboutSelected => SelectedMenuItem?.Key == "About";
    public string CurrentRuntimeMode => runtimeOptions.Mode;
    public string CommunicationDevicesPath => "config/communication/devices.json";
    public string CommunicationTagsPath => "config/communication/tags.json";
    public bool IsSimulationMode => runtimeOptions.IsSimulation;
    public bool IsRealPlcMode => runtimeOptions.IsRealPlc;
    public bool CanMockConnect => IsSimulationMode;
    public bool CanTestRealConnection =>
        IsRealPlcMode && SelectedCommunicationDevice?.SupportsRealPlcConnectionTest == true;

    public SettingsShellViewModel(
        RuntimeOptions runtimeOptions,
        ICommunicationConfigQueryService communicationConfigQueryService,
        ICommunicationConfigManagementService communicationConfigManagementService,
        ICommunicationDeviceTestService communicationDeviceTestService,
        ISimulatorConnectionControlService simulatorConnectionControlService,
        IAppRuntimeLogService logService)
    {
        this.runtimeOptions = runtimeOptions;
        this.communicationConfigQueryService = communicationConfigQueryService;
        this.communicationConfigManagementService = communicationConfigManagementService;
        this.communicationDeviceTestService = communicationDeviceTestService;
        this.simulatorConnectionControlService = simulatorConnectionControlService;

        InjectLog(logService);
        Title = "系统设置 Settings";

        MenuItems.Add(new SettingsMenuItemViewModel("Communication", "通信设置", "PLC 协议、地址、周期"));
        MenuItems.Add(new SettingsMenuItemViewModel("Tag", "Tag 设置", "Tag 定义导入导出"));
        MenuItems.Add(new SettingsMenuItemViewModel("Alarm", "报警设置", "规则、阈值、上传"));
        MenuItems.Add(new SettingsMenuItemViewModel("Vision", "视觉设置", "视觉地址与配方"));
        MenuItems.Add(new SettingsMenuItemViewModel("Mes", "MES 设置", "接口地址与端点"));
        MenuItems.Add(new SettingsMenuItemViewModel("Log", "日志设置", "等级、路径、保留"));
        MenuItems.Add(new SettingsMenuItemViewModel("User", "用户设置", "Demo 用户与权限"));
        MenuItems.Add(new SettingsMenuItemViewModel("About", "关于 / 升级", "版本与升级信息"));

        SelectedMenuItem = MenuItems.First();
        SeedDemoData();
        LoadCommunicationSettingsCommand.Execute(null);
    }

    partial void OnSelectedMenuItemChanged(SettingsMenuItemViewModel? value)
    {
        OnPropertyChanged(nameof(IsCommunicationSelected));
        OnPropertyChanged(nameof(IsTagSelected));
        OnPropertyChanged(nameof(IsAlarmSelected));
        OnPropertyChanged(nameof(IsVisionSelected));
        OnPropertyChanged(nameof(IsMesSelected));
        OnPropertyChanged(nameof(IsLogSelected));
        OnPropertyChanged(nameof(IsUserSelected));
        OnPropertyChanged(nameof(IsAboutSelected));
    }

    partial void OnSelectedCommunicationDeviceChanged(CommunicationDeviceSettingsItemViewModel? value)
    {
        MockConnectCommand.NotifyCanExecuteChanged();
        TestRealDeviceConnectionCommand.NotifyCanExecuteChanged();
        _ = LoadSelectedDeviceTagsAsync();
    }

    [RelayCommand]
    private void SelectMenu(SettingsMenuItemViewModel? menuItem)
    {
        if (menuItem is not null)
        {
            SelectedMenuItem = menuItem;
        }
    }

    [RelayCommand]
    private async Task LoadCommunicationSettingsAsync()
    {
        await RunBusyAsync(async () =>
        {
            var devices = await communicationConfigQueryService.GetDevicesAsync();
            allCommunicationTags = await communicationConfigQueryService.GetTagsAsync();
            CommunicationDevices.Clear();
            CommunicationValidationMessages.Clear();

            foreach (var device in devices)
                CommunicationDevices.Add(CommunicationDeviceSettingsItemViewModel.FromDto(device));

            SelectedCommunicationDevice = CommunicationDevices.FirstOrDefault();
            CommunicationSettings.TestConnectionResult =
                $"通信配置已加载。当前运行模式：{CurrentRuntimeMode}。";
            CommunicationSettings.ConfigStatus = "已从最新 devices.json / tags.json 加载通信配置。";
            Log.LogInfo(LogModule.Configuration, "通信配置已加载到设置页。");
        }, "加载通信配置...");
    }

    [RelayCommand(CanExecute = nameof(CanMockConnect))]
    private async Task MockConnectAsync()
    {
        if (!IsSimulationMode)
        {
            CommunicationSettings.TestConnectionResult = "当前为真实设备模式，MOCK连接不生效。";
            Log.LogWarning(LogModule.Configuration, "真实设备模式下拦截 MOCK连接。");
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await simulatorConnectionControlService.MockConnectAsync("PLC");
            CommunicationSettings.TestConnectionResult =
                $"{result.Message} 时间：{result.ConnectedAt:yyyy-MM-dd HH:mm:ss}";
            Log.LogInfo(LogModule.Configuration, "设置页 MOCK连接已执行。");
        }, "执行 MOCK连接...");
    }

    [RelayCommand(CanExecute = nameof(CanTestRealConnection))]
    private async Task TestRealDeviceConnectionAsync()
    {
        if (!IsRealPlcMode)
        {
            CommunicationSettings.TestConnectionResult = "当前为模拟器模式，测试连接不访问真实 PLC。";
            Log.LogWarning(LogModule.Configuration, "模拟器模式下拦截真实 PLC 测试连接。");
            return;
        }

        if (SelectedCommunicationDevice is null)
        {
            CommunicationSettings.TestConnectionResult = "请先选择要测试的 PLC 设备。";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await communicationDeviceTestService.TestDeviceConnectionAsync(SelectedCommunicationDevice.DeviceId);
            CommunicationSettings.LastTestDeviceId = result.DeviceId;
            CommunicationSettings.LastTestEndpoint = result.Port.HasValue ? $"{result.Host}:{result.Port}" : result.Host ?? "-";
            CommunicationSettings.LastTestProtocol = $"{result.Protocol} / {CommunicationSettings.LastTestEndpoint}";
            CommunicationSettings.LastTestResult = result.IsSuccess ? "成功" : "失败";
            CommunicationSettings.LastTestElapsedMs = result.ElapsedMs;
            CommunicationSettings.LastTestErrorMessage = result.ErrorMessage ?? "-";
            CommunicationSettings.LastTestTime = result.TestedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            CommunicationSettings.TestConnectionResult =
                $"{(result.IsSuccess ? "成功" : "失败")}：{result.Name} ({result.Protocol} {CommunicationSettings.LastTestEndpoint})，耗时 {result.ElapsedMs} ms。{result.Message}";
            Log.LogInfo(LogModule.Configuration, $"真实 PLC 测试连接完成：{result.DeviceId}，成功={result.IsSuccess}。");
        }, "测试真实 PLC 连接...");
    }

    [RelayCommand]
    private async Task ValidateCommunicationConfigAsync()
    {
        await RunBusyAsync(async () =>
        {
            var validation = await communicationConfigManagementService.ValidateAsync(BuildCommunicationSnapshot());
            UpdateValidationMessages(validation);
            CommunicationSettings.ConfigStatus = validation.IsValid
                ? "配置校验通过。"
                : "配置校验失败，请先修复错误。";
            CommunicationSettings.TestConnectionResult = CommunicationSettings.ConfigStatus;
            Log.LogInfo(LogModule.Configuration, $"通信配置校验完成：IsValid={validation.IsValid}。");
        }, "校验通信配置...");
    }

    [RelayCommand]
    private async Task ApplyCommunicationConfigAsync()
    {
        await RunBusyAsync(async () =>
        {
            var result = await communicationConfigManagementService.ApplyAsync(BuildCommunicationSnapshot());
            UpdateValidationMessages(result.Validation);
            CommunicationSettings.ConfigStatus = result.Message;
            CommunicationSettings.TestConnectionResult = result.Message;

            if (result.IsSuccess)
            {
                foreach (var device in CommunicationDevices)
                    device.HasUnsavedChanges = false;

                CommunicationSettings.HasUnsavedChanges = false;
                allCommunicationTags = await communicationConfigQueryService.GetTagsAsync();
            }

            Log.LogInfo(LogModule.Configuration, $"通信配置应用完成：Success={result.IsSuccess}。");
        }, "应用通信配置...");
    }

    [RelayCommand]
    private void ResetCommunicationToDefault()
    {
        if (SelectedCommunicationDevice is not null)
        {
            SelectedCommunicationDevice.ResetDraft();
        }

        CommunicationSettings.HasUnsavedChanges = CommunicationDevices.Any(x => x.HasUnsavedChanges);
        CommunicationSettings.TestConnectionResult = "当前设备未应用更改已恢复为加载时的配置快照。";
        Log.LogInfo(LogModule.Configuration, "通信设置已恢复默认。");
    }

    [RelayCommand]
    private void ImportTagConfig()
    {
        TagSettings.ConfigFilePath = CommunicationTagsPath;
        TagSettings.HasUnsavedChanges = false;
        Log.LogInfo(LogModule.Configuration, "Tag 配置导入完成。");
    }

    [RelayCommand]
    private void ExportTagConfig()
    {
        TagSettings.ConfigFilePath = "config/communication/tags.export.json";
        Log.LogInfo(LogModule.Configuration, "Tag 配置导出完成。");
    }

    [RelayCommand]
    private void ReloadTagConfig()
    {
        TagSettings.TagDefinitions.Clear();
        SeedTags();
        TagSettings.HasUnsavedChanges = false;
    }

    [RelayCommand]
    private void SaveTagConfig()
    {
        TagSettings.HasUnsavedChanges = false;
        TagSettings.ConfigFilePath = CommunicationTagsPath;
    }

    [RelayCommand]
    private void EnableAlarmRule(AlarmRuleSettingsItem? rule)
    {
        if (rule is null) return;
        rule.IsEnabled = true;
        AlarmSettings.HasUnsavedChanges = true;
    }

    [RelayCommand]
    private void DisableAlarmRule(AlarmRuleSettingsItem? rule)
    {
        if (rule is null) return;
        rule.IsEnabled = false;
        AlarmSettings.HasUnsavedChanges = true;
    }

    [RelayCommand]
    private void SaveAlarmRules()
    {
        AlarmSettings.HasUnsavedChanges = false;
    }

    [RelayCommand]
    private void ReloadAlarmRules()
    {
        AlarmSettings.AlarmRules.Clear();
        SeedAlarmRules();
        AlarmSettings.HasUnsavedChanges = false;
    }

    [RelayCommand]
    private async Task TestVisionConnectionAsync()
    {
        await RunBusyAsync(async () =>
        {
            await Task.Delay(120);
            VisionSettings.TestConnectionResult = $"Mock Vision connected: {VisionSettings.VisionEndpoint}";
        }, "测试视觉连接...");
    }

    [RelayCommand]
    private void SaveVisionSettings()
    {
        VisionSettings.HasUnsavedChanges = false;
        VisionSettings.TestConnectionResult = "视觉设置已保存到内存配置。";
    }

    [RelayCommand]
    private void ReloadRecipes()
    {
        VisionSettings.AvailableRecipes.Clear();
        VisionSettings.AvailableRecipes.Add("Recipe-A");
        VisionSettings.AvailableRecipes.Add("Recipe-B");
        VisionSettings.AvailableRecipes.Add("Recipe-Demo-NG");
        VisionSettings.DefaultRecipe = "Recipe-A";
    }

    [RelayCommand]
    private async Task TestMesConnectionAsync()
    {
        await RunBusyAsync(async () =>
        {
            await Task.Delay(120);
            MesSettings.TestConnectionResult = IsRealPlcMode
                ? $"真实 MES 配置预览: {MesSettings.MesBaseUrl}"
                : $"Mock MES connected: {MesSettings.MesBaseUrl}";
        }, "测试 MES 连接...");
    }

    [RelayCommand]
    private void SaveMesSettings()
    {
        MesSettings.HasUnsavedChanges = false;
        MesSettings.TestConnectionResult = "MES 设置已保存到内存配置。";
    }

    [RelayCommand]
    private void ResetMesSettings()
    {
        MesSettings = new MesSettingsViewModel();
    }

    [RelayCommand]
    private void SaveLogSettings()
    {
        LogSettings.HasUnsavedChanges = false;
    }

    [RelayCommand]
    private void OpenLogFolder()
    {
        LogSettings.OperationMessage = $"日志目录预览：{LogSettings.LogFilePath}";
    }

    [RelayCommand]
    private void ResetLogSettings()
    {
        LogSettings = new LogSettingsViewModel();
    }

    private void SeedDemoData()
    {
        SeedTags();
        SeedAlarmRules();
        ReloadRecipes();
    }

    private void SeedTags()
    {
        TagSettings.TagDefinitions.Add(new TagDefinitionSettingsItem("Line.Speed", "DB1.DBD0", "Double", "PLC", false));
        TagSettings.TagDefinitions.Add(new TagDefinitionSettingsItem("Pressure.Value", "DB1.DBD4", "Double", "PLC", true));
        TagSettings.TagDefinitions.Add(new TagDefinitionSettingsItem("Conveyor01.Fault", "DB1.DBX8.0", "Bool", "PLC", true));
        TagSettings.TagDefinitions.Add(new TagDefinitionSettingsItem("Vision.Result", "vision/result", "String", "Vision", false));
        TagSettings.SelectedTagDefinition = TagSettings.TagDefinitions.FirstOrDefault();
    }

    private void SeedAlarmRules()
    {
        AlarmSettings.AlarmRules.Add(new AlarmRuleSettingsItem("ALM-HIGH-TEMP", "Process.Temperature", true, 80.0, "Warning", 1000, true));
        AlarmSettings.AlarmRules.Add(new AlarmRuleSettingsItem("ALM-HIGH-PRESSURE", "Pressure.Value", true, 0.8, "Warning", 500, true));
        AlarmSettings.AlarmRules.Add(new AlarmRuleSettingsItem("ALM-CONVEYOR-FAULT", "Conveyor01.Fault", true, 1.0, "Critical", 0, true));
        AlarmSettings.SelectedAlarmRule = AlarmSettings.AlarmRules.FirstOrDefault();
    }

    private async Task LoadSelectedDeviceTagsAsync()
    {
        CommunicationTagPreviews.Clear();

        if (SelectedCommunicationDevice is null)
            return;

        isLoadingDeviceDraft = true;
        try
        {
            CommunicationSettings.SelectedProtocol = SelectedCommunicationDevice.Protocol;
            CommunicationSettings.PlcIpAddress = SelectedCommunicationDevice.Host ?? string.Empty;
            CommunicationSettings.PlcPort = SelectedCommunicationDevice.Port ?? 0;
            CommunicationSettings.Timeout = SelectedCommunicationDevice.TimeoutMs;
            CommunicationSettings.AutoReconnect = SelectedCommunicationDevice.AutoReconnect;
            CommunicationSettings.HasUnsavedChanges = CommunicationDevices.Any(x => x.HasUnsavedChanges);
        }
        finally
        {
            isLoadingDeviceDraft = false;
        }

        var tags = await communicationConfigQueryService.GetTagsAsync(SelectedCommunicationDevice.DeviceId);
        foreach (var tag in tags)
            CommunicationTagPreviews.Add(CommunicationTagPreviewItemViewModel.FromDto(tag));
    }

    private void MarkSelectedDeviceDirty()
    {
        if (isLoadingDeviceDraft || SelectedCommunicationDevice is null)
            return;

        SelectedCommunicationDevice.HasUnsavedChanges = true;
        CommunicationSettings.HasUnsavedChanges = true;
    }

    private CommunicationConfigSnapshotDto BuildCommunicationSnapshot()
    {
        return new CommunicationConfigSnapshotDto(
            CommunicationDevices.Select(x => x.ToDto()).ToArray(),
            allCommunicationTags);
    }

    private void UpdateValidationMessages(CommunicationConfigValidationResult validation)
    {
        CommunicationValidationMessages.Clear();

        if (validation.Issues.Count == 0)
        {
            CommunicationValidationMessages.Add("配置校验通过。");
            return;
        }

        foreach (var issue in validation.Issues)
            CommunicationValidationMessages.Add($"[{issue.Severity}] {issue.Code} {issue.Message}");
    }
}

public sealed class SettingsMenuItemViewModel
{
    public string Key { get; }
    public string Title { get; }
    public string Description { get; }

    public SettingsMenuItemViewModel(string key, string title, string description)
    {
        Key = key;
        Title = title;
        Description = description;
    }
}

public partial class CommunicationSettingsViewModel : ObservableObject
{
    public ObservableCollection<string> Protocols { get; } = new(new[] { "ModbusTcp", "SiemensS7", "Mqtt", "OpcUa", "Serial" });

    [ObservableProperty] private string selectedProtocol = "ModbusTcp";
    [ObservableProperty] private string plcIpAddress = "127.0.0.1";
    [ObservableProperty] private int plcPort = 502;
    [ObservableProperty] private int pollingInterval = 500;
    [ObservableProperty] private int timeout = 3000;
    [ObservableProperty] private bool autoReconnect = true;
    [ObservableProperty] private string testConnectionResult = "尚未测试连接。";
    [ObservableProperty] private string lastTestDeviceId = "-";
    [ObservableProperty] private string lastTestProtocol = "-";
    [ObservableProperty] private string lastTestEndpoint = "-";
    [ObservableProperty] private string lastTestResult = "-";
    [ObservableProperty] private long lastTestElapsedMs;
    [ObservableProperty] private string lastTestErrorMessage = "-";
    [ObservableProperty] private string lastTestTime = "-";
    [ObservableProperty] private string configStatus = "尚未加载通信配置。";
    [ObservableProperty] private bool hasUnsavedChanges;

    partial void OnSelectedProtocolChanged(string value) => HasUnsavedChanges = true;
    partial void OnPlcIpAddressChanged(string value) => HasUnsavedChanges = true;
    partial void OnPlcPortChanged(int value) => HasUnsavedChanges = true;
    partial void OnPollingIntervalChanged(int value) => HasUnsavedChanges = true;
    partial void OnTimeoutChanged(int value) => HasUnsavedChanges = true;
    partial void OnAutoReconnectChanged(bool value) => HasUnsavedChanges = true;
}

public partial class CommunicationDeviceSettingsItemViewModel : ObservableObject
{
    private readonly CommunicationDeviceConfigDto loadedSnapshot;

    [ObservableProperty] private string deviceId;
    [ObservableProperty] private string name;
    [ObservableProperty] private string protocol;
    [ObservableProperty] private bool enabled;
    [ObservableProperty] private string? host;
    [ObservableProperty] private int? port;
    [ObservableProperty] private int timeoutMs;
    [ObservableProperty] private int retryCount;
    [ObservableProperty] private bool autoReconnect;
    [ObservableProperty] private string parameterSummary;
    [ObservableProperty] private bool hasUnsavedChanges;

    public string Endpoint => Port.HasValue ? $"{Host}:{Port}" : Host ?? "-";
    public bool IsModbusTcp => Protocol.Contains("Modbus", StringComparison.OrdinalIgnoreCase);
    public bool IsSiemensS7 => Protocol.Contains("S7", StringComparison.OrdinalIgnoreCase) ||
                               Protocol.Contains("Siemens", StringComparison.OrdinalIgnoreCase);
    public bool IsMqtt => Protocol.Contains("Mqtt", StringComparison.OrdinalIgnoreCase);
    public bool SupportsRealPlcConnectionTest =>
        Protocol.Contains("Modbus", StringComparison.OrdinalIgnoreCase) ||
        Protocol.Contains("S7", StringComparison.OrdinalIgnoreCase) ||
        Protocol.Contains("Opc", StringComparison.OrdinalIgnoreCase) ||
        Protocol.Contains("Serial", StringComparison.OrdinalIgnoreCase);

    private CommunicationDeviceSettingsItemViewModel(
        string deviceId,
        string name,
        string protocol,
        bool enabled,
        string? host,
        int? port,
        int timeoutMs,
        int retryCount,
        bool autoReconnect,
        string parameterSummary,
        CommunicationDeviceConfigDto loadedSnapshot)
    {
        this.loadedSnapshot = loadedSnapshot;
        this.deviceId = deviceId;
        this.name = name;
        this.protocol = protocol;
        this.enabled = enabled;
        this.host = host;
        this.port = port;
        this.timeoutMs = timeoutMs;
        this.retryCount = retryCount;
        this.autoReconnect = autoReconnect;
        this.parameterSummary = parameterSummary;
    }

    public ObservableCollection<CommunicationProtocolParameterItemViewModel> ProtocolParameters { get; } = new();

    public static CommunicationDeviceSettingsItemViewModel FromDto(CommunicationDeviceConfigDto dto)
    {
        var parameters = dto.Parameters.Count == 0
            ? "-"
            : string.Join("; ", dto.Parameters.Select(x => $"{x.Key}={x.Value}"));

        var item = new CommunicationDeviceSettingsItemViewModel(
            dto.DeviceId,
            dto.Name,
            dto.Protocol,
            dto.Enabled,
            dto.Host,
            dto.Port,
            dto.TimeoutMs,
            dto.RetryCount,
            dto.AutoReconnect,
            parameters,
            dto);

        foreach (var parameter in dto.Parameters.OrderBy(x => x.Key))
            item.ProtocolParameters.Add(new CommunicationProtocolParameterItemViewModel(parameter.Key, parameter.Value, item.MarkDirty));

        return item;
    }

    public void ResetDraft()
    {
        DeviceId = loadedSnapshot.DeviceId;
        Name = loadedSnapshot.Name;
        Protocol = loadedSnapshot.Protocol;
        Enabled = loadedSnapshot.Enabled;
        Host = loadedSnapshot.Host;
        Port = loadedSnapshot.Port;
        TimeoutMs = loadedSnapshot.TimeoutMs;
        RetryCount = loadedSnapshot.RetryCount;
        AutoReconnect = loadedSnapshot.AutoReconnect;
        ParameterSummary = loadedSnapshot.Parameters.Count == 0
            ? "-"
            : string.Join("; ", loadedSnapshot.Parameters.Select(x => $"{x.Key}={x.Value}"));

        ProtocolParameters.Clear();
        foreach (var parameter in loadedSnapshot.Parameters.OrderBy(x => x.Key))
            ProtocolParameters.Add(new CommunicationProtocolParameterItemViewModel(parameter.Key, parameter.Value, MarkDirty));

        HasUnsavedChanges = false;
    }

    public CommunicationDeviceConfigDto ToDto()
    {
        return new CommunicationDeviceConfigDto(
            DeviceId,
            Name,
            Protocol,
            Enabled,
            Host,
            Port,
            TimeoutMs,
            RetryCount,
            AutoReconnect,
            ProtocolParameters.ToDictionary(
                x => x.Key,
                x => x.Value,
                StringComparer.OrdinalIgnoreCase));
    }

    partial void OnHostChanged(string? value)
    {
        OnPropertyChanged(nameof(Endpoint));
        MarkDirty();
    }

    partial void OnPortChanged(int? value)
    {
        OnPropertyChanged(nameof(Endpoint));
        MarkDirty();
    }

    partial void OnProtocolChanged(string value)
    {
        OnPropertyChanged(nameof(IsModbusTcp));
        OnPropertyChanged(nameof(IsSiemensS7));
        OnPropertyChanged(nameof(IsMqtt));
        OnPropertyChanged(nameof(SupportsRealPlcConnectionTest));
        MarkDirty();
    }

    partial void OnNameChanged(string value) => MarkDirty();
    partial void OnEnabledChanged(bool value) => MarkDirty();
    partial void OnTimeoutMsChanged(int value) => MarkDirty();
    partial void OnRetryCountChanged(int value) => MarkDirty();
    partial void OnAutoReconnectChanged(bool value) => MarkDirty();

    private void MarkDirty() => HasUnsavedChanges = true;
}

public partial class CommunicationProtocolParameterItemViewModel : ObservableObject
{
    private readonly Action markDirty;

    [ObservableProperty] private string key;
    [ObservableProperty] private string value;

    public CommunicationProtocolParameterItemViewModel(string key, string value, Action markDirty)
    {
        this.markDirty = markDirty;
        this.key = key;
        this.value = value;
    }

    partial void OnValueChanged(string value) => markDirty();
}

public partial class CommunicationTagPreviewItemViewModel : ObservableObject
{
    [ObservableProperty] private string name;
    [ObservableProperty] private string deviceId;
    [ObservableProperty] private string addressOrTopic;
    [ObservableProperty] private string dataType;
    [ObservableProperty] private int scanRateMs;
    [ObservableProperty] private bool isWritable;

    private CommunicationTagPreviewItemViewModel(
        string name,
        string deviceId,
        string addressOrTopic,
        string dataType,
        int scanRateMs,
        bool isWritable)
    {
        this.name = name;
        this.deviceId = deviceId;
        this.addressOrTopic = addressOrTopic;
        this.dataType = dataType;
        this.scanRateMs = scanRateMs;
        this.isWritable = isWritable;
    }

    public static CommunicationTagPreviewItemViewModel FromDto(CommunicationTagConfigDto dto)
    {
        var addressOrTopic = !string.IsNullOrWhiteSpace(dto.Topic)
            ? $"{dto.Topic}{(string.IsNullOrWhiteSpace(dto.PayloadPath) ? string.Empty : $" | {dto.PayloadPath}")}"
            : dto.Address;

        return new CommunicationTagPreviewItemViewModel(
            dto.Name,
            dto.DeviceId,
            addressOrTopic,
            dto.DataType,
            dto.ScanRateMs,
            dto.IsWritable);
    }
}

public partial class TagSettingsViewModel : ObservableObject
{
    public ObservableCollection<TagDefinitionSettingsItem> TagDefinitions { get; } = new();
    [ObservableProperty] private TagDefinitionSettingsItem? selectedTagDefinition;
    [ObservableProperty] private string configFilePath = "config/communication/tags.json";
    [ObservableProperty] private bool hasUnsavedChanges;
}

public partial class AlarmSettingsViewModel : ObservableObject
{
    public ObservableCollection<AlarmRuleSettingsItem> AlarmRules { get; } = new();
    [ObservableProperty] private AlarmRuleSettingsItem? selectedAlarmRule;
    [ObservableProperty] private bool hasUnsavedChanges;
}

public partial class VisionSettingsViewModel : ObservableObject
{
    public ObservableCollection<string> AvailableRecipes { get; } = new();
    [ObservableProperty] private string visionEndpoint = "http://mock-vision/api";
    [ObservableProperty] private string defaultRecipe = "Recipe-A";
    [ObservableProperty] private int inspectionTimeout = 3000;
    [ObservableProperty] private string testConnectionResult = "尚未测试视觉系统。";
    [ObservableProperty] private bool hasUnsavedChanges;

    partial void OnVisionEndpointChanged(string value) => HasUnsavedChanges = true;
    partial void OnDefaultRecipeChanged(string value) => HasUnsavedChanges = true;
    partial void OnInspectionTimeoutChanged(int value) => HasUnsavedChanges = true;
}

public partial class MesSettingsViewModel : ObservableObject
{
    [ObservableProperty] private string mesBaseUrl = "http://mock-mes/api";
    [ObservableProperty] private string apiToken = "demo-token";
    [ObservableProperty] private bool useMockMes = true;
    [ObservableProperty] private string getWorkOrderEndpoint = "/workorders/current";
    [ObservableProperty] private string uploadResultEndpoint = "/production-results";
    [ObservableProperty] private string uploadAlarmEndpoint = "/alarms";
    [ObservableProperty] private string testConnectionResult = "尚未测试 MES。";
    [ObservableProperty] private bool hasUnsavedChanges;

    partial void OnMesBaseUrlChanged(string value) => HasUnsavedChanges = true;
    partial void OnApiTokenChanged(string value) => HasUnsavedChanges = true;
    partial void OnUseMockMesChanged(bool value) => HasUnsavedChanges = true;
    partial void OnGetWorkOrderEndpointChanged(string value) => HasUnsavedChanges = true;
    partial void OnUploadResultEndpointChanged(string value) => HasUnsavedChanges = true;
    partial void OnUploadAlarmEndpointChanged(string value) => HasUnsavedChanges = true;
}

public partial class LogSettingsViewModel : ObservableObject
{
    public ObservableCollection<string> LogLevels { get; } = new(new[] { "Debug", "Info", "Warning", "Error" });

    [ObservableProperty] private string selectedLogLevel = "Info";
    [ObservableProperty] private string logFilePath = "logs/smart-scada-.log";
    [ObservableProperty] private int retentionDays = 14;
    [ObservableProperty] private bool enableUiLogOutput = true;
    [ObservableProperty] private string operationMessage = "日志配置当前为 Demo 内存状态。";
    [ObservableProperty] private bool hasUnsavedChanges;

    partial void OnSelectedLogLevelChanged(string value) => HasUnsavedChanges = true;
    partial void OnLogFilePathChanged(string value) => HasUnsavedChanges = true;
    partial void OnRetentionDaysChanged(int value) => HasUnsavedChanges = true;
    partial void OnEnableUiLogOutputChanged(bool value) => HasUnsavedChanges = true;
}

public partial class UserSettingsViewModel : ObservableObject
{
    [ObservableProperty] private string currentUserName = "Operator";
    [ObservableProperty] private string currentRole = "Demo Operator";
    [ObservableProperty] private bool enableLogin = false;
    [ObservableProperty] private string message = "当前深入完善阶段用户设置仅保留演示字段，暂不实现完整权限系统。";
}

public partial class AboutSettingsViewModel : ObservableObject
{
    [ObservableProperty] private string productName = "SCADA Demo Platform";
    [ObservableProperty] private string version = "0.1.0-demo";
    [ObservableProperty] private string updateChannel = "Local Demo";
    [ObservableProperty] private string message = "升级功能为预留扩展点，当前阶段不接远程更新服务。";
}

public partial class TagDefinitionSettingsItem : ObservableObject
{
    [ObservableProperty] private string tagName;
    [ObservableProperty] private string address;
    [ObservableProperty] private string dataType;
    [ObservableProperty] private string source;
    [ObservableProperty] private bool writable;

    public TagDefinitionSettingsItem(string tagName, string address, string dataType, string source, bool writable)
    {
        this.tagName = tagName;
        this.address = address;
        this.dataType = dataType;
        this.source = source;
        this.writable = writable;
    }
}

public partial class AlarmRuleSettingsItem : ObservableObject
{
    [ObservableProperty] private string ruleName;
    [ObservableProperty] private string tagName;
    [ObservableProperty] private bool isEnabled;
    [ObservableProperty] private double threshold;
    [ObservableProperty] private string level;
    [ObservableProperty] private int delayMs;
    [ObservableProperty] private bool uploadToMes;

    public ObservableCollection<string> Levels { get; } = new(new[] { "Info", "Warning", "Critical" });

    public AlarmRuleSettingsItem(
        string ruleName,
        string tagName,
        bool isEnabled,
        double threshold,
        string level,
        int delayMs,
        bool uploadToMes)
    {
        this.ruleName = ruleName;
        this.tagName = tagName;
        this.isEnabled = isEnabled;
        this.threshold = threshold;
        this.level = level;
        this.delayMs = delayMs;
        this.uploadToMes = uploadToMes;
    }
}
