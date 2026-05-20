using SmartScada.Domain.Alarms;
using SmartScada.Domain.Tags;

namespace SmartScada.Application.Interfaces.Runtime;

public abstract record RuntimeEvent(DateTime OccurredAt);

public sealed record TagValueChangedEvent(
    string TagName,
    object? Value,
    TagQuality Quality,
    DateTime Timestamp)
    : RuntimeEvent(DateTime.UtcNow);

public sealed record AlarmRaisedEvent(
    string AlarmId,
    string TagName,
    AlarmLevel Level,
    string Message,
    DateTime RaisedAt)
    : RuntimeEvent(DateTime.UtcNow);

public sealed record AlarmStateChangedEvent(
    string AlarmId,
    string Status,
    DateTime ChangedAt)
    : RuntimeEvent(DateTime.UtcNow);

public sealed record MesUploadChangedEvent(
    string TaskId,
    string TaskType,
    string WorkOrderNo,
    string BusinessKey,
    string Status,
    DateTime ChangedAt)
    : RuntimeEvent(DateTime.UtcNow);
