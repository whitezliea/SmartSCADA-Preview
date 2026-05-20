namespace SmartScada.Domain.Alarms;

public enum AlarmCondition
{
    GreaterThan,
    LessThan,
    EqualTo,
    NotEqualTo,
    GreaterThanOrEqual,
    LessThanOrEqual,
    Changed,
    OnTrue,
    OnFalse,
    QualityBad,
    RateOfChange
}
