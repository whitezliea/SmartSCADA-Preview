using SmartScada.Domain.Common;

namespace SmartScada.Domain.Alarms;

public sealed class AlarmId : ValueObject
{
    public string Value { get; }

    public AlarmId(string value)
    {
        Value = value;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
