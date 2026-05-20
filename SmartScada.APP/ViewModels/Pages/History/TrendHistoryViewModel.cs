using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.Services.Toasts;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.History;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Logs;

namespace SmartScada.App.ViewModels.Pages.History;

public partial class TrendHistoryViewModel : PageViewModelBase
{
    private const double ChartWidth = 820;
    private const double ChartHeight = 220;

    private readonly ITagQueryService tagQueryService;
    private readonly IHistorianQueryService historianQueryService;
    private readonly IToastService toastService;

    public override string PageKey => "History";

    public ObservableCollection<string> AvailableTags { get; } = new();
    public ObservableCollection<string> TimeRanges { get; } = new() { "Last 10 minutes", "Last 1 hour", "Today" };
    public ObservableCollection<HistoryRowViewModel> HistoryRows { get; } = new();

    [ObservableProperty]
    private string selectedTag = string.Empty;

    [ObservableProperty]
    private string selectedTimeRange = "Last 10 minutes";

    [ObservableProperty]
    private PointCollection trendPoints = new();

    [ObservableProperty]
    private bool isQuerying;

    [ObservableProperty]
    private string queryMessage = "Select a tag and time range to query history.";

    [ObservableProperty]
    private double minValue;

    [ObservableProperty]
    private double maxValue;

    public TrendHistoryViewModel(
        ITagQueryService tagQueryService,
        IHistorianQueryService historianQueryService,
        IToastService toastService,
        IAppRuntimeLogService logService)
    {
        this.tagQueryService = tagQueryService;
        this.historianQueryService = historianQueryService;
        this.toastService = toastService;

        InjectLog(logService);
        Log.LogDebug(LogModule.ViewModel, "TrendHistoryViewModel created.");

        Title = "Trend History";
    }

    public override async Task InitializeAsync(object? parameter = null)
    {
        await LoadTagsAsync();

        var requestedTag = parameter as string;
        if (!string.IsNullOrWhiteSpace(requestedTag) && AvailableTags.Contains(requestedTag))
        {
            SelectedTag = requestedTag;
            await QueryHistoryAsync();
            return;
        }

        if (AvailableTags.Count > 0)
        {
            SelectedTag = AvailableTags.Contains("Line.Speed") ? "Line.Speed" : AvailableTags[0];
            await QueryHistoryAsync();
        }
    }

    [RelayCommand]
    private async Task QueryHistoryAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedTag))
        {
            QueryMessage = "Please select a tag first.";
            toastService.ShowWarning(QueryMessage);
            return;
        }

        try
        {
            IsQuerying = true;
            QueryMessage = "Querying history from SQLite...";

            var (from, to) = ResolveQueryRange();
            var points = await historianQueryService.QueryTagHistoryAsync(
                SelectedTag,
                from,
                to,
                maxPoints: 1000);

            HistoryRows.Clear();
            foreach (var row in points.Select(ToHistoryRow))
                HistoryRows.Add(row);

            RefreshTrendPoints();
            var qualitySummary = string.Join(", ",
                HistoryRows
                    .GroupBy(x => x.Quality)
                    .Select(x => $"{x.Key}:{x.Count()}"));
            QueryMessage = $"Query completed: {SelectedTag}, {HistoryRows.Count} records, {qualitySummary}.";
            Log.LogInfo(LogModule.Command, QueryMessage);
        }
        finally
        {
            IsQuerying = false;
        }
    }

    [RelayCommand]
    private async Task ExportHistoryAsync()
    {
        if (HistoryRows.Count == 0)
        {
            toastService.ShowWarning("No history data to export.");
            return;
        }

        var exportDir = Path.Combine(AppContext.BaseDirectory, "exports", "history");
        Directory.CreateDirectory(exportDir);

        var safeTag = SelectedTag.Replace('.', '_');
        var filePath = Path.Combine(exportDir, $"{safeTag}_{DateTime.Now:yyyyMMddHHmmss}.csv");

        var builder = new StringBuilder();
        builder.AppendLine("Time,Value,Quality,ArchiveReason");

        foreach (var row in HistoryRows)
        {
            builder.AppendLine(string.Join(',',
                row.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                row.ValueText,
                row.Quality,
                row.ArchiveReason));
        }

        await File.WriteAllTextAsync(filePath, builder.ToString(), Encoding.UTF8);
        QueryMessage = $"CSV exported: {filePath}";
        toastService.ShowSuccess("History CSV exported.");
        Log.LogInfo(LogModule.Command, QueryMessage);
    }

    [RelayCommand]
    private void ClearChart()
    {
        HistoryRows.Clear();
        TrendPoints = new PointCollection();
        MinValue = 0;
        MaxValue = 0;
        QueryMessage = "Trend and history data cleared.";
    }

    private async Task LoadTagsAsync()
    {
        var tags = await tagQueryService.GetAllTagsAsync();

        AvailableTags.Clear();
        foreach (var tag in tags.OrderBy(x => x.Name))
            AvailableTags.Add(tag.Name);
    }

    private (DateTime From, DateTime To) ResolveQueryRange()
    {
        var to = DateTime.UtcNow;
        var duration = SelectedTimeRange switch
        {
            "Last 1 hour" => TimeSpan.FromHours(1),
            "Today" => TimeSpan.FromDays(1),
            _ => TimeSpan.FromMinutes(10)
        };

        return (to - duration, to);
    }

    private static HistoryRowViewModel ToHistoryRow(TagHistoryPointDto point)
    {
        var isNumeric = TryConvertToDouble(point.Value, out var numericValue);

        return new HistoryRowViewModel
        {
            Time = point.Timestamp.ToLocalTime(),
            Value = numericValue,
            ValueText = point.Value ?? string.Empty,
            IsNumeric = isNumeric,
            Quality = point.Quality,
            ArchiveReason = point.ArchiveReason
        };
    }

    private static bool TryConvertToDouble(string? value, out double numericValue)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out numericValue))
            return true;

        if (double.TryParse(value, out numericValue))
            return true;

        if (bool.TryParse(value, out var boolean))
        {
            numericValue = boolean ? 1 : 0;
            return true;
        }

        return false;
    }

    private void RefreshTrendPoints()
    {
        var numericRows = HistoryRows.Where(x => x.IsNumeric).ToArray();
        if (numericRows.Length == 0)
        {
            TrendPoints = new PointCollection();
            MinValue = 0;
            MaxValue = 0;
            return;
        }

        MinValue = numericRows.Min(x => x.Value);
        MaxValue = numericRows.Max(x => x.Value);
        var range = Math.Max(MaxValue - MinValue, 0.001);
        var points = new PointCollection();

        for (var i = 0; i < numericRows.Length; i++)
        {
            var x = numericRows.Length == 1 ? 0 : i * ChartWidth / (numericRows.Length - 1);
            var normalized = (numericRows[i].Value - MinValue) / range;
            var y = ChartHeight - normalized * ChartHeight;
            points.Add(new Point(x, y));
        }

        TrendPoints = points;
    }
}
