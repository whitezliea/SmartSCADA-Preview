namespace SmartScada.Infrastructure.Storage.Db.Entities;

public sealed class TagHistoryEntity
{
    public Guid Id { get; set; }
    public string TagName { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string Quality { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string ArchiveReason { get; set; } = string.Empty;
}
