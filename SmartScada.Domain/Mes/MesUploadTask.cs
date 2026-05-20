namespace SmartScada.Domain.Mes;

public sealed class MesUploadTask
{
    private const int DefaultMaxRetryCount = 3;

    public string Id { get; }
    public string WorkOrderNo { get; }
    public string TaskType { get; }
    public string BusinessKey { get; }
    public string PayloadJson { get; }
    public MesUploadStatus Status { get; private set; }
    public int RetryCount { get; private set; }
    public int MaxRetryCount { get; }
    public DateTime CreatedAt { get; }
    public DateTime? LastAttemptAt { get; private set; }
    public DateTime? NextRetryAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public DateTime? DeadLetterAt { get; private set; }
    public string? DeadLetterReason { get; private set; }
    public string? ErrorMessage { get; private set; }

    public MesUploadTask(string id, string workOrderNo)
        : this(id, workOrderNo, "Unknown", id, "{}")
    {
    }

    public MesUploadTask(
        string id,
        string workOrderNo,
        string taskType,
        string businessKey,
        string payloadJson,
        int maxRetryCount = DefaultMaxRetryCount)
    {
        Id = id;
        WorkOrderNo = workOrderNo;
        TaskType = string.IsNullOrWhiteSpace(taskType) ? "Unknown" : taskType;
        BusinessKey = string.IsNullOrWhiteSpace(businessKey) ? id : businessKey;
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        MaxRetryCount = Math.Max(1, maxRetryCount);
        Status = MesUploadStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public MesUploadTask(
        string id,
        string workOrderNo,
        string taskType,
        string businessKey,
        string payloadJson,
        MesUploadStatus status,
        int retryCount,
        int maxRetryCount,
        DateTime createdAt,
        DateTime? lastAttemptAt,
        DateTime? nextRetryAt,
        DateTime? completedAt,
        DateTime? deadLetterAt,
        string? deadLetterReason,
        string? errorMessage)
    {
        Id = id;
        WorkOrderNo = workOrderNo;
        TaskType = string.IsNullOrWhiteSpace(taskType) ? "Unknown" : taskType;
        BusinessKey = string.IsNullOrWhiteSpace(businessKey) ? id : businessKey;
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        Status = status;
        RetryCount = Math.Max(0, retryCount);
        MaxRetryCount = Math.Max(1, maxRetryCount);
        CreatedAt = createdAt == default ? DateTime.UtcNow : createdAt;
        LastAttemptAt = lastAttemptAt;
        NextRetryAt = nextRetryAt;
        CompletedAt = completedAt;
        DeadLetterAt = deadLetterAt;
        DeadLetterReason = deadLetterReason;
        ErrorMessage = errorMessage;
    }

    public void StartUpload(DateTime? now = null)
    {
        Status = MesUploadStatus.Uploading;
        LastAttemptAt = now ?? DateTime.UtcNow;
    }

    public void CompleteSuccess(DateTime? now = null)
    {
        Status = MesUploadStatus.Success;
        CompletedAt = now ?? DateTime.UtcNow;
        NextRetryAt = null;
        DeadLetterAt = null;
        DeadLetterReason = null;
        ErrorMessage = null;
    }

    public void Fail(string error)
    {
        Status = MesUploadStatus.Failed;
        ErrorMessage = error;
    }

    public void Retry(DateTime? now = null)
    {
        var timestamp = now ?? DateTime.UtcNow;
        Status = MesUploadStatus.Retrying;
        RetryCount++;
        LastAttemptAt = timestamp;
        NextRetryAt = timestamp;
    }

    public void FailAndScheduleRetry(string error, DateTime? now = null)
    {
        var timestamp = now ?? DateTime.UtcNow;
        ErrorMessage = error;
        RetryCount++;
        LastAttemptAt = timestamp;

        if (RetryCount >= MaxRetryCount)
        {
            Status = MesUploadStatus.DeadLetter;
            DeadLetterAt = timestamp;
            DeadLetterReason = error;
            NextRetryAt = null;
            return;
        }

        Status = MesUploadStatus.Retrying;
        NextRetryAt = timestamp.AddSeconds(CalculateBackoffSeconds(RetryCount));
    }

    public bool IsDueForRetry(DateTime now)
    {
        if (Status is MesUploadStatus.Success or MesUploadStatus.Uploading or MesUploadStatus.DeadLetter)
            return false;

        return NextRetryAt is null || NextRetryAt <= now;
    }

    private static double CalculateBackoffSeconds(int retryCount) =>
        Math.Min(60, Math.Pow(2, Math.Max(1, retryCount)) * 5);
}
