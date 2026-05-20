namespace SmartScada.Infrastructure.Storage.Db.Entities;

public sealed class EventHistoryEntity
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? BusinessKey { get; set; }
    public string? Severity { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }
    public DateTime Timestamp { get; set; }
}
