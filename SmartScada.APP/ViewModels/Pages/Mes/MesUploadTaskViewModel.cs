using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Mes;

namespace SmartScada.App.ViewModels.Pages.Mes;

public partial class MesUploadTaskViewModel : SelectableItemViewModelBase
{
    [ObservableProperty]
    private string taskType = string.Empty;

    [ObservableProperty]
    private string businessKey = string.Empty;

    [ObservableProperty]
    private DateTime createdTime;

    [ObservableProperty]
    private string lastAttemptTime = "--";

    [ObservableProperty]
    private string nextRetryTime = "--";

    [ObservableProperty]
    private string deadLetterTime = "--";

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private int retryCount;

    [ObservableProperty]
    private string lastError = string.Empty;

    public MesUploadTaskViewModel(MesUploadTask task)
    {
        Id = task.Id;
        DisplayName = task.Id;
        TaskType = string.IsNullOrWhiteSpace(task.TaskType) ? ResolveTaskType(task.Id) : task.TaskType;
        BusinessKey = task.BusinessKey;
        CreatedTime = task.CreatedAt.ToLocalTime();
        Status = task.Status == MesUploadStatus.Success ? "Uploaded" : task.Status.ToString();
        RetryCount = task.RetryCount;
        LastError = task.ErrorMessage ?? string.Empty;
        LastAttemptTime = FormatTime(task.LastAttemptAt);
        NextRetryTime = FormatTime(task.NextRetryAt);
        DeadLetterTime = FormatTime(task.DeadLetterAt);
    }

    private static string ResolveTaskType(string taskId)
    {
        if (taskId.StartsWith("ProductionResult", StringComparison.OrdinalIgnoreCase))
        {
            return "ProductionResult";
        }

        if (taskId.StartsWith("VisionResult", StringComparison.OrdinalIgnoreCase))
        {
            return "VisionResult";
        }

        if (taskId.StartsWith("AlarmEvent", StringComparison.OrdinalIgnoreCase))
        {
            return "AlarmEvent";
        }

        return "Unknown";
    }

    private static string FormatTime(DateTime? timestamp) =>
        timestamp is null ? "--" : timestamp.Value.ToLocalTime().ToString("HH:mm:ss");
}
