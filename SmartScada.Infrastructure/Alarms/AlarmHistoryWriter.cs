using SmartScada.Domain.Alarms;
using SmartScada.Infrastructure.Storage.Events;

namespace SmartScada.Infrastructure.Alarms;

public sealed class AlarmHistoryWriter
{
    private readonly object syncRoot = new();
    private readonly List<AlarmHistoryRecord> records = new();
    private readonly EventHistoryWriter? eventHistoryWriter;

    public AlarmHistoryWriter(EventHistoryWriter? eventHistoryWriter = null)
    {
        this.eventHistoryWriter = eventHistoryWriter;
    }

    public Task AppendAsync(Alarm alarm, string action, CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            records.Add(new AlarmHistoryRecord(
                alarm.Id.Value,
                alarm.TagName,
                alarm.Level,
                alarm.Status,
                action,
                alarm.Message,
                DateTime.UtcNow));
        }

        if (eventHistoryWriter is not null)
        {
            _ = eventHistoryWriter.AppendAsync(
                eventType: "AlarmEvent",
                source: "Alarm",
                message: $"{action}: {alarm.Message}",
                businessKey: alarm.Id.Value,
                severity: alarm.Level.ToString(),
                payloadJson: null,
                cancellationToken: cancellationToken);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AlarmHistoryRecord>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        lock (syncRoot)
        {
            return Task.FromResult<IReadOnlyList<AlarmHistoryRecord>>(
                records.OrderByDescending(x => x.RecordedAt).Take(count).ToArray());
        }
    }
}

public sealed record AlarmHistoryRecord(
    string AlarmId,
    string TagName,
    AlarmLevel Level,
    AlarmStatus Status,
    string Action,
    string Message,
    DateTime RecordedAt);
