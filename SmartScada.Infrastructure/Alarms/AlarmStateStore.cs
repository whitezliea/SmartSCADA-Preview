using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;

namespace SmartScada.Infrastructure.Alarms;

public sealed class AlarmStateStore
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, Alarm> activeByRuleId = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Alarm> history = new();
    private readonly Dictionary<string, DateTime> pendingSinceByRuleId = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Alarm> GetAll()
    {
        lock (syncRoot)
            return history.OrderByDescending(x => x.RaisedAt).ToArray();
    }

    public IReadOnlyList<Alarm> GetCurrent()
    {
        lock (syncRoot)
            return history
                .Where(x => x.Status is AlarmStatus.Active or AlarmStatus.Acknowledged)
                .OrderByDescending(x => x.RaisedAt)
                .ToArray();
    }

    public Alarm? Get(AlarmId alarmId)
    {
        lock (syncRoot)
            return history.FirstOrDefault(x => x.Id.Equals(alarmId));
    }

    public Result Acknowledge(AlarmId alarmId, string acknowledgedBy)
    {
        lock (syncRoot)
        {
            var alarm = history.FirstOrDefault(x => x.Id.Equals(alarmId));
            if (alarm is null)
                return Result.Failure("Alarm not found.");

            if (alarm.Status == AlarmStatus.Cleared)
                return Result.Success();

            alarm.Acknowledge(acknowledgedBy);
            return Result.Success();
        }
    }

    public Result Clear(AlarmId alarmId)
    {
        lock (syncRoot)
        {
            var alarm = history.FirstOrDefault(x => x.Id.Equals(alarmId));
            if (alarm is null)
                return Result.Failure("Alarm not found.");

            alarm.Clear();
            activeByRuleId.Remove(GetRuleIdFromAlarmId(alarm.Id.Value));
            pendingSinceByRuleId.Remove(GetRuleIdFromAlarmId(alarm.Id.Value));
            return Result.Success();
        }
    }

    public Alarm? ApplyRuleState(AlarmRule rule, bool active, string message)
    {
        lock (syncRoot)
        {
            if (!active)
            {
                pendingSinceByRuleId.Remove(rule.RuleId);

                if (activeByRuleId.Remove(rule.RuleId, out var existing))
                    existing.Clear();

                return null;
            }

            if (activeByRuleId.ContainsKey(rule.RuleId))
                return null;

            var now = DateTime.UtcNow;
            if (rule.DelayMs > 0)
            {
                if (!pendingSinceByRuleId.TryGetValue(rule.RuleId, out var pendingSince))
                {
                    pendingSinceByRuleId[rule.RuleId] = now;
                    return null;
                }

                if (now - pendingSince < TimeSpan.FromMilliseconds(rule.DelayMs))
                    return null;
            }

            var alarm = new Alarm(
                new AlarmId($"{rule.RuleId}-{now:yyyyMMddHHmmssfff}"),
                rule.TagName,
                rule.Severity,
                message);

            activeByRuleId[rule.RuleId] = alarm;
            history.Add(alarm);
            pendingSinceByRuleId.Remove(rule.RuleId);
            return alarm;
        }
    }

    public Alarm RaiseManualAlarm(
        string alarmCode,
        string tagName,
        AlarmLevel level,
        string message)
    {
        lock (syncRoot)
        {
            if (activeByRuleId.TryGetValue(alarmCode, out var current))
                return current;

            var now = DateTime.UtcNow;
            var alarm = new Alarm(
                new AlarmId($"{alarmCode}-{now:yyyyMMddHHmmssfff}"),
                tagName,
                level,
                message);

            activeByRuleId[alarmCode] = alarm;
            history.Add(alarm);
            return alarm;
        }
    }

    public void Seed(IEnumerable<Alarm> alarms)
    {
        lock (syncRoot)
        {
            foreach (var alarm in alarms)
            {
                history.Add(alarm);
                if (alarm.Status is AlarmStatus.Active or AlarmStatus.Acknowledged)
                    activeByRuleId[GetRuleIdFromAlarmId(alarm.Id.Value)] = alarm;
            }
        }
    }

    private static string GetRuleIdFromAlarmId(string alarmId)
    {
        var lastSeparator = alarmId.LastIndexOf('-');
        return lastSeparator <= 0 ? alarmId : alarmId[..lastSeparator];
    }
}
