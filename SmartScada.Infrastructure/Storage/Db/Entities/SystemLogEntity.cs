namespace SmartScada.Infrastructure.Storage.Db.Entities;

public sealed class SystemLogEntity
{
    public Guid Id { get; set; }
    public string Level { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; }
}
