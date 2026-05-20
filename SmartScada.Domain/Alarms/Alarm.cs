using SmartScada.Domain.Common;

namespace SmartScada.Domain.Alarms;

public sealed class Alarm : Entity<AlarmId>
{
    public string TagName { get; private set; }
    public AlarmLevel Level { get; private set; }
    public AlarmStatus Status { get; private set; }
    public string Message { get; private set; }
    public DateTime RaisedAt { get; private set; }
    public DateTime? AcknowledgedAt { get; private set; }
    public DateTime? ClearedAt { get; private set; }
    public string? AcknowledgedBy { get; private set; }

    public Alarm(
        AlarmId id,
        string tagName,
        AlarmLevel level,
        string message)
        : base(id)
    {
        TagName = tagName;
        Level = level;
        Message = message;
        Status = AlarmStatus.Active;
        RaisedAt = DateTime.UtcNow;
    }

    public void Acknowledge(string by)
    {
        Status = AlarmStatus.Acknowledged;
        AcknowledgedAt = DateTime.UtcNow;
        AcknowledgedBy = by;
    }

    public void Clear()
    {
        Status = AlarmStatus.Cleared;
        ClearedAt = DateTime.UtcNow;
    }
}
