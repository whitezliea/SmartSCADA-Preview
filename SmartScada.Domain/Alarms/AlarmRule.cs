namespace SmartScada.Domain.Alarms;

public sealed class AlarmRule
{
    public string RuleId { get; }
    public string TagName { get; }
    public AlarmCondition Condition { get; }
    public object? Threshold { get; }
    public string MessageTemplate { get; }
    public double Deadband { get; }
    public int DelayMs { get; }
    public double Hysteresis { get; }
    public AlarmLevel Severity { get; }
    public bool Enabled { get; }

    public AlarmRule(
        string tagName,
        AlarmCondition condition,
        object? threshold,
        string messageTemplate)
        : this(
            $"ALM-{NormalizeRulePart(tagName)}-{condition}",
            tagName,
            condition,
            threshold,
            messageTemplate,
            AlarmLevel.Warning,
            enabled: true)
    {
    }

    public AlarmRule(
        string ruleId,
        string tagName,
        AlarmCondition condition,
        object? threshold,
        string messageTemplate,
        AlarmLevel severity,
        bool enabled = true,
        double deadband = 0,
        int delayMs = 0,
        double hysteresis = 0)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
            throw new ArgumentException("Alarm rule id is required.", nameof(ruleId));
        if (string.IsNullOrWhiteSpace(tagName))
            throw new ArgumentException("Alarm rule tag name is required.", nameof(tagName));
        if (delayMs < 0)
            throw new ArgumentOutOfRangeException(nameof(delayMs), "Alarm delay cannot be negative.");
        if (deadband < 0)
            throw new ArgumentOutOfRangeException(nameof(deadband), "Alarm deadband cannot be negative.");
        if (hysteresis < 0)
            throw new ArgumentOutOfRangeException(nameof(hysteresis), "Alarm hysteresis cannot be negative.");

        RuleId = ruleId.Trim();
        TagName = tagName.Trim();
        Condition = condition;
        Threshold = threshold;
        MessageTemplate = string.IsNullOrWhiteSpace(messageTemplate)
            ? $"{TagName} alarm"
            : messageTemplate.Trim();
        Severity = severity;
        Enabled = enabled;
        Deadband = deadband;
        DelayMs = delayMs;
        Hysteresis = hysteresis;
    }

    private static string NormalizeRulePart(string value) =>
        value
            .Replace(".", "-", StringComparison.Ordinal)
            .Replace("_", "-", StringComparison.Ordinal)
            .ToUpperInvariant();
}
