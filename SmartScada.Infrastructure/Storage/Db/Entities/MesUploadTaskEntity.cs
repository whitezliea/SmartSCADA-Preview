namespace SmartScada.Infrastructure.Storage.Db.Entities;

public sealed class MesUploadTaskEntity
{
    public string Id { get; set; } = string.Empty;
    public string WorkOrderNo { get; set; } = string.Empty;
    public string TaskType { get; set; } = string.Empty;
    public string BusinessKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public int MaxRetryCount { get; set; } = 3;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public DateTime? NextRetryAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DeadLetterAt { get; set; }
    public string? DeadLetterReason { get; set; }
    public string? ErrorMessage { get; set; }
}
