using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;
using SmartScada.Domain.Tags;

namespace SmartScada.Infrastructure.Alarms;

public sealed class AlarmEvaluationService : IAlarmEvaluationService, IAlarmQueryService, IAlarmCommandService
{
    private readonly IAlarmRuleRepository ruleRepository;
    private readonly ITagQueryService tagQueryService;
    private readonly AlarmStateStore stateStore;
    private readonly AlarmHistoryWriter historyWriter;
    private readonly IAlarmNotificationDispatcher? notificationDispatcher;
    private readonly Dictionary<string, TagValue> lastValues = new(StringComparer.OrdinalIgnoreCase);

    public AlarmEvaluationService(
        IAlarmRuleRepository ruleRepository,
        ITagQueryService tagQueryService,
        AlarmStateStore stateStore,
        AlarmHistoryWriter historyWriter,
        IAlarmNotificationDispatcher? notificationDispatcher = null,
        ITagSubscriptionService? tagSubscriptionService = null)
    {
        this.ruleRepository = ruleRepository;
        this.tagQueryService = tagQueryService;
        this.stateStore = stateStore;
        this.historyWriter = historyWriter;
        this.notificationDispatcher = notificationDispatcher;

        if (tagSubscriptionService is not null)
        {
            var tagNames = ruleRepository.GetAllAsync().GetAwaiter().GetResult().Select(x => x.TagName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            tagSubscriptionService.SubscribeAsync(tagNames, tag => _ = EvaluateTagAsync(tag)).GetAwaiter().GetResult();
        }
    }

    public async Task<Result> EvaluateTagAsync(Tag tag, CancellationToken cancellationToken = default)
    {
        var rules = await ruleRepository.GetByTagAsync(tag.Name, cancellationToken);

        foreach (var rule in rules.Where(x => x.Enabled))
        {
            var active = IsRuleActive(rule, tag);
            var message = FormatMessage(rule, tag);
            var alarm = stateStore.ApplyRuleState(rule, active, message);

            if (alarm is not null)
            {
                await historyWriter.AppendAsync(alarm, "Raised", cancellationToken);
                if (notificationDispatcher is not null)
                    await notificationDispatcher.DispatchRaisedAsync(alarm, cancellationToken);
            }
        }

        lastValues[tag.Name] = tag.CurrentValue;
        return Result.Success();
    }

    public async Task<Result> EvaluateAllAsync(CancellationToken cancellationToken = default)
    {
        var tags = await tagQueryService.GetAllTagsAsync();
        foreach (var tag in tags)
            await EvaluateTagAsync(tag, cancellationToken);

        return Result.Success();
    }

    public Task<IReadOnlyList<Alarm>> GetCurrentAlarmsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(stateStore.GetCurrent());

    public async Task<IReadOnlyList<Alarm>> GetAllAlarmsAsync()
    {
        await EvaluateAllAsync();
        return stateStore.GetAll();
    }

    public async Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync()
    {
        await EvaluateAllAsync();
        return stateStore.GetCurrent();
    }

    public Task<Alarm?> GetAlarmAsync(AlarmId alarmId) =>
        Task.FromResult(stateStore.Get(alarmId));

    public async Task<Result<Alarm>> RaiseAlarmAsync(
        string source,
        string alarmCode,
        AlarmLevel level,
        string message,
        string? tagName = null,
        string? deviceId = null)
    {
        var normalizedCode = string.IsNullOrWhiteSpace(alarmCode)
            ? $"ALM-{source.ToUpperInvariant()}"
            : alarmCode.Trim();

        var alarm = stateStore.RaiseManualAlarm(
            normalizedCode,
            string.IsNullOrWhiteSpace(tagName) ? source : tagName,
            level,
            message);

        await historyWriter.AppendAsync(alarm, "Raised");
        if (notificationDispatcher is not null)
            await notificationDispatcher.DispatchRaisedAsync(alarm);
        return Result<Alarm>.Success(alarm);
    }

    public async Task<Result> AcknowledgeAlarmAsync(AlarmId alarmId, string acknowledgedBy)
    {
        var result = stateStore.Acknowledge(alarmId, acknowledgedBy);
        var alarm = stateStore.Get(alarmId);
        if (result.IsSuccess && alarm is not null)
        {
            await historyWriter.AppendAsync(alarm, "Acknowledged");
            if (notificationDispatcher is not null)
                await notificationDispatcher.DispatchStateChangedAsync(alarm, "Acknowledged");
        }

        return result;
    }

    public async Task<Result> ClearAlarmAsync(AlarmId alarmId)
    {
        var result = stateStore.Clear(alarmId);
        var alarm = stateStore.Get(alarmId);
        if (result.IsSuccess && alarm is not null)
        {
            await historyWriter.AppendAsync(alarm, "Cleared");
            if (notificationDispatcher is not null)
                await notificationDispatcher.DispatchStateChangedAsync(alarm, "Cleared");
        }

        return result;
    }

    public Task<Result> SuppressAlarmAsync(AlarmId alarmId)
    {
        var alarm = stateStore.Get(alarmId);
        if (alarm is null)
            return Task.FromResult(Result.Failure("Alarm not found."));

        return Task.FromResult(Result.Success());
    }

    private bool IsRuleActive(AlarmRule rule, Tag tag)
    {
        if (rule.Condition == AlarmCondition.QualityBad)
            return tag.Quality is TagQuality.Bad or TagQuality.Uncertain or TagQuality.Stale;

        var value = tag.CurrentValue.Value;
        var threshold = rule.Threshold;

        return rule.Condition switch
        {
            AlarmCondition.GreaterThan => ToDouble(value) > ToDouble(threshold) + rule.Deadband,
            AlarmCondition.GreaterThanOrEqual => ToDouble(value) >= ToDouble(threshold) + rule.Deadband,
            AlarmCondition.LessThan => ToDouble(value) < ToDouble(threshold) - rule.Deadband,
            AlarmCondition.LessThanOrEqual => ToDouble(value) <= ToDouble(threshold) - rule.Deadband,
            AlarmCondition.EqualTo => EqualsNormalized(value, threshold),
            AlarmCondition.NotEqualTo => !EqualsNormalized(value, threshold),
            AlarmCondition.OnTrue => ToBool(value),
            AlarmCondition.OnFalse => !ToBool(value),
            AlarmCondition.Changed => lastValues.TryGetValue(tag.Name, out var last) && !Equals(last.Value, value),
            AlarmCondition.RateOfChange => IsRateOfChangeActive(rule, tag),
            _ => false
        };
    }

    private bool IsRateOfChangeActive(AlarmRule rule, Tag tag)
    {
        if (!lastValues.TryGetValue(tag.Name, out var last))
            return false;

        var elapsedSeconds = Math.Max(0.001, (tag.CurrentValue.Timestamp - last.Timestamp).TotalSeconds);
        var rate = Math.Abs(ToDouble(tag.CurrentValue.Value) - ToDouble(last.Value)) / elapsedSeconds;
        return rate > ToDouble(rule.Threshold);
    }

    private static string FormatMessage(AlarmRule rule, Tag tag) =>
        rule.MessageTemplate
            .Replace("{TagName}", tag.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{Value}", Convert.ToString(tag.CurrentValue.Value) ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{Quality}", tag.Quality.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Threshold}", Convert.ToString(rule.Threshold) ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    private static bool EqualsNormalized(object? left, object? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        if (double.TryParse(Convert.ToString(left), out var leftNumber) &&
            double.TryParse(Convert.ToString(right), out var rightNumber))
            return Math.Abs(leftNumber - rightNumber) < 0.000001;

        return string.Equals(Convert.ToString(left), Convert.ToString(right), StringComparison.OrdinalIgnoreCase);
    }

    private static double ToDouble(object? value)
    {
        if (value is null)
            return 0;

        if (value is bool boolean)
            return boolean ? 1 : 0;

        return double.TryParse(Convert.ToString(value), out var parsed) ? parsed : 0;
    }

    private static bool ToBool(object? value) =>
        value switch
        {
            bool boolean => boolean,
            int integer => integer != 0,
            double number => Math.Abs(number) > 0.000001,
            string text when bool.TryParse(text, out var parsed) => parsed,
            string text when double.TryParse(text, out var parsed) => Math.Abs(parsed) > 0.000001,
            _ => false
        };
}
