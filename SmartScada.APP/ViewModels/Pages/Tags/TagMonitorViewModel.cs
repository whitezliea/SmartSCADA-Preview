using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.App.ViewModels.Pages.History;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Logs;

namespace SmartScada.App.ViewModels.Pages.Tags;

public partial class TagMonitorViewModel : PageViewModelBase
{
    private readonly ITagQueryService tagQueryService;
    private readonly ITagWriteService tagWriteService;
    private readonly IAlarmQueryService alarmQueryService;
    private readonly INavigationService navigationService;
    private readonly IDialogService dialogService;
    private readonly IToastService toastService;
    private readonly DispatcherTimer refreshTimer;
    private readonly Dictionary<string, string?> lastValues = new(StringComparer.OrdinalIgnoreCase);
    private string? pendingTagName;

    public override string PageKey => "Tags";

    public ObservableCollection<TagItemViewModel> Tags { get; } = new();
    public ICollectionView FilteredTags { get; }

    public ObservableCollection<string> QuickViewFilters { get; } = new() { "关键Tag", "报警Tag", "命令Tag", "质量异常", "最近变化", "全部Tag" };
    public ObservableCollection<string> SourceFilters { get; } = new() { "All", "PLC", "Vision", "MES", "Simulator", "Manual", "Calculated" };
    public ObservableCollection<string> DeviceFilters { get; } = new() { "All" };
    public ObservableCollection<string> AlarmFilters { get; } = new() { "All", "AlarmEnabled", "ActiveAlarm" };
    public ObservableCollection<string> WritableFilters { get; } = new() { "All", "Writable", "ReadOnly" };

    [ObservableProperty]
    private string selectedQuickView = "关键Tag";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(WriteTagValueCommand))]
    private TagItemViewModel? selectedTag;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string sourceFilter = "All";

    [ObservableProperty]
    private string deviceFilter = "All";

    [ObservableProperty]
    private string alarmFilter = "All";

    [ObservableProperty]
    private string writableFilter = "All";

    [ObservableProperty]
    private bool showAdvancedColumns;

    [ObservableProperty]
    private int totalTagCount;

    [ObservableProperty]
    private int importantTagCount;

    [ObservableProperty]
    private int activeAlarmTagCount;

    [ObservableProperty]
    private int qualityIssueTagCount;

    [ObservableProperty]
    private int writableTagCount;

    [ObservableProperty]
    private int recentlyChangedTagCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(WriteTagValueCommand))]
    private string manualWriteValue = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(WriteTagValueCommand))]
    private bool canWriteSelectedTag;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(WriteTagValueCommand))]
    private bool isWriting;

    [ObservableProperty]
    private string writeResultMessage = string.Empty;

    public TagMonitorViewModel(
        ITagQueryService tagQueryService,
        ITagWriteService tagWriteService,
        IAlarmQueryService alarmQueryService,
        INavigationService navigationService,
        IDialogService dialogService,
        IToastService toastService,
        IAppRuntimeLogService logService)
    {
        this.tagQueryService = tagQueryService;
        this.tagWriteService = tagWriteService;
        this.alarmQueryService = alarmQueryService;
        this.navigationService = navigationService;
        this.dialogService = dialogService;
        this.toastService = toastService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "TagMonitorViewModel 构造完成");

        Title = "Tag 实时数据";

        FilteredTags = CollectionViewSource.GetDefaultView(Tags);
        FilteredTags.Filter = FilterTag;
        FilteredTags.SortDescriptions.Add(new SortDescription(nameof(TagItemViewModel.StatusPriority), ListSortDirection.Ascending));
        FilteredTags.SortDescriptions.Add(new SortDescription(nameof(TagItemViewModel.GroupName), ListSortDirection.Ascending));
        FilteredTags.SortDescriptions.Add(new SortDescription(nameof(TagItemViewModel.TagName), ListSortDirection.Ascending));
        FilteredTags.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TagItemViewModel.GroupName)));

        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        refreshTimer.Tick += async (_, _) => await RefreshTagsSilentlyAsync();
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        pendingTagName = parameter as string;
        ScadaLogger.Debug($"TagMonitor(Tag 监控) 页面初始化, 导航参数 TagName={pendingTagName ?? "无"}, 启动1秒定时刷新");
        await LoadTagsAsync();
        refreshTimer.Start();
    }

    public override async Task RefreshAsync()
    {
        ScadaLogger.Debug("TagMonitor: 手动刷新页面");
        await LoadTagsAsync();
    }

    public override Task OnNavigatedFromAsync()
    {
        ScadaLogger.Debug("TagMonitor: 离开页面，停止定时刷新");
        refreshTimer.Stop();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RefreshTagsAsync()
    {
        ScadaLogger.Debug("TagMonitor: 用户点击【刷新 Tag】按钮");
        await LoadTagsAsync();
        toastService.ShowInfo("Tag 已刷新");
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task WriteTagValueAsync()
    {
        if (SelectedTag is null)
        {
            return;
        }

        ScadaLogger.Debug($"TagMonitor: 用户点击【写入 Tag】→ {SelectedTag.TagName} = {ManualWriteValue}");

        if (!SelectedTag.IsWritable)
        {
            toastService.ShowWarning("当前 Tag 不可写");
            return;
        }

        if (!TryConvertValue(SelectedTag.DataType, ManualWriteValue, out var typedValue, out var error))
        {
            WriteResultMessage = error;
            toastService.ShowError(error);
            return;
        }

        var confirmed = await dialogService.ConfirmAsync(
            "写入 Tag",
            $"确认向 {SelectedTag.TagName} 写入 {typedValue} 吗？");

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsWriting = true;
            WriteResultMessage = "正在写入...";

            await RunBusyAsync(async () =>
            {
                var result = await tagWriteService.WriteTagValueAsync(SelectedTag.TagName, typedValue);
                if (result.IsFailure)
                {
                    WriteResultMessage = result.Error ?? "写入失败";
                    toastService.ShowError(WriteResultMessage);
                    return;
                }

                Log.LogInfo(LogModule.Command, $"Tag 写入成功: {SelectedTag.TagName} = {typedValue}");
                WriteResultMessage = $"写入成功：{SelectedTag.TagName} = {typedValue}";
                toastService.ShowSuccess("Tag 写入成功");
                pendingTagName = SelectedTag.TagName;
                await LoadTagsAsync();
            }, "正在写入 Tag...");
        }
        finally
        {
            IsWriting = false;
        }
    }

    [RelayCommand]
    private Task NavigateToDeviceAsync()
    {
        ScadaLogger.Debug($"TagMonitor: 点击跳转到设备 → DeviceMonitor, DeviceName={SelectedTag?.DeviceName}");
        return SelectedTag is null
            ? Task.CompletedTask
            : navigationService.NavigateToAsync<DeviceMonitorViewModel>(SelectedTag.DeviceName);
    }

    [RelayCommand]
    private Task NavigateToAlarmAsync()
    {
        ScadaLogger.Debug($"TagMonitor: 点击跳转到报警 → AlarmCenter, TagName={SelectedTag?.TagName}");
        return SelectedTag is null
            ? Task.CompletedTask
            : navigationService.NavigateToAsync<AlarmCenterViewModel>(SelectedTag.TagName);
    }

    [RelayCommand]
    private Task NavigateToHistoryAsync()
    {
        ScadaLogger.Debug($"TagMonitor: 点击跳转到趋势 → TrendHistory, TagName={SelectedTag?.TagName}");
        return SelectedTag is null
            ? Task.CompletedTask
            : navigationService.NavigateToAsync<TrendHistoryViewModel>(SelectedTag.TagName);
    }

    [RelayCommand]
    private void ClearFilter()
    {
        ScadaLogger.Debug("TagMonitor: 用户点击【清除筛选】按钮");
        SearchText = string.Empty;
        SelectedQuickView = "关键Tag";
        SourceFilter = "All";
        DeviceFilter = "All";
        AlarmFilter = "All";
        WritableFilter = "All";
        FilteredTags.Refresh();
    }

    private async Task LoadTagsAsync()
    {
        await RunBusyAsync(RefreshTagCollectionAsync, "正在加载 Tag...");
    }

    private async Task RefreshTagsSilentlyAsync()
    {
        if (IsBusy || IsWriting)
        {
            return;
        }

        await RefreshTagCollectionAsync();
    }

    private async Task RefreshTagCollectionAsync()
    {
        var selectedName = pendingTagName ?? SelectedTag?.TagName;
        var activeAlarms = await alarmQueryService.GetActiveAlarmsAsync();
        var activeAlarmTags = activeAlarms.Select(a => a.TagName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tags = await tagQueryService.GetAllTagsAsync();

        Tags.Clear();
        foreach (var tag in tags)
        {
            var currentValue = Convert.ToString(tag.CurrentValue.Value, CultureInfo.InvariantCulture);
            var isRecentlyChanged = lastValues.TryGetValue(tag.Name, out var oldValue)
                && !string.Equals(oldValue, currentValue, StringComparison.Ordinal);

            Tags.Add(new TagItemViewModel(tag, activeAlarmTags.Contains(tag.Name), isRecentlyChanged));
            lastValues[tag.Name] = currentValue;
        }

        RefreshSummaryCounts();
        RefreshDeviceFilters();
        FilteredTags.Refresh();

        if (!string.IsNullOrWhiteSpace(selectedName))
        {
            SelectedTag = Tags.FirstOrDefault(x => x.TagName.Equals(selectedName, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(pendingTagName))
        {
            SearchText = pendingTagName;
            FilteredTags.Refresh();
            pendingTagName = null;
        }
    }

    private void RefreshSummaryCounts()
    {
        TotalTagCount = Tags.Count;
        ImportantTagCount = Tags.Count(t => t.IsImportant);
        ActiveAlarmTagCount = Tags.Count(t => t.HasActiveAlarm);
        QualityIssueTagCount = Tags.Count(t => t.HasQualityIssue);
        WritableTagCount = Tags.Count(t => t.IsWritable);
        RecentlyChangedTagCount = Tags.Count(t => t.IsRecentlyChanged);
    }

    private void RefreshDeviceFilters()
    {
        var current = DeviceFilter;
        DeviceFilters.Clear();
        DeviceFilters.Add("All");

        foreach (var device in Tags.Select(t => t.DeviceName).Distinct().OrderBy(x => x))
        {
            DeviceFilters.Add(device);
        }

        DeviceFilter = DeviceFilters.Contains(current) ? current : "All";
    }

    partial void OnSelectedTagChanged(TagItemViewModel? value)
    {
        ScadaLogger.Debug($"TagMonitor: 选中 Tag 变化 → {value?.TagName ?? "null"}");
        CanWriteSelectedTag = value?.IsWritable == true;
        ManualWriteValue = value?.Value?.ToString() ?? string.Empty;
    }

    partial void OnSearchTextChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 搜索文本变化 → \"{value}\"");
        FilteredTags.Refresh();
    }
    partial void OnSelectedQuickViewChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 快速视图切换 → {value}");
        FilteredTags.Refresh();
    }
    partial void OnSourceFilterChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 数据源筛选 → {value}");
        FilteredTags.Refresh();
    }
    partial void OnDeviceFilterChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 设备筛选 → {value}");
        FilteredTags.Refresh();
    }
    partial void OnAlarmFilterChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 报警筛选 → {value}");
        FilteredTags.Refresh();
    }
    partial void OnWritableFilterChanged(string value)
    {
        ScadaLogger.Debug($"TagMonitor: 可写筛选 → {value}");
        FilteredTags.Refresh();
    }

    private bool FilterTag(object obj)
    {
        if (obj is not TagItemViewModel tag)
        {
            return false;
        }

        var matchesSearch = string.IsNullOrWhiteSpace(SearchText)
            || tag.TagName.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || tag.DisplayName.Contains(SearchText, StringComparison.OrdinalIgnoreCase);

        var matchesQuickView = SelectedQuickView switch
        {
            "关键Tag" => tag.IsImportant,
            "报警Tag" => tag.AlarmEnabled || tag.HasActiveAlarm,
            "命令Tag" => tag.IsCommandTag || tag.IsWritable,
            "质量异常" => tag.HasQualityIssue,
            "最近变化" => tag.IsRecentlyChanged,
            "全部Tag" => true,
            _ => true
        };
        var matchesSource = SourceFilter == "All" || tag.Source == SourceFilter;
        var matchesDevice = DeviceFilter == "All" || tag.DeviceName == DeviceFilter;
        var matchesAlarm = AlarmFilter switch
        {
            "AlarmEnabled" => tag.AlarmEnabled,
            "ActiveAlarm" => tag.HasActiveAlarm,
            _ => true
        };
        var matchesWritable = WritableFilter switch
        {
            "Writable" => tag.IsWritable,
            "ReadOnly" => !tag.IsWritable,
            _ => true
        };

        return matchesSearch && matchesQuickView && matchesSource && matchesDevice && matchesAlarm && matchesWritable;
    }

    private bool CanWrite()
    {
        return SelectedTag?.IsWritable == true
            && !IsWriting
            && !string.IsNullOrWhiteSpace(ManualWriteValue);
    }

    private static bool TryConvertValue(string dataType, string input, out object value, out string error)
    {
        value = input;
        error = string.Empty;

        switch (dataType)
        {
            case "Bool":
                if (bool.TryParse(input, out var boolValue))
                {
                    value = boolValue;
                    return true;
                }
                break;

            case "Int16":
            case "Int32":
                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                {
                    value = intValue;
                    return true;
                }
                break;

            case "Float32":
            case "Float64":
                if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
                {
                    value = doubleValue;
                    return true;
                }
                break;

            case "String":
                value = input;
                return true;

            case "DateTime":
                if (DateTime.TryParse(input, CultureInfo.CurrentCulture, out var dateTimeValue))
                {
                    value = dateTimeValue;
                    return true;
                }
                break;
        }

        error = $"输入值与数据类型 {dataType} 不匹配。";
        return false;
    }
}
