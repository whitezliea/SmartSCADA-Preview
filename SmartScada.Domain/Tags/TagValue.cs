using SmartScada.Domain.Common;

namespace SmartScada.Domain.Tags;

public sealed class TagValue : ValueObject
{
    public object? Value { get; }
    public DateTime Timestamp { get; }

    public TagValue(object? value, DateTime timestamp)
    {
        Value = value;
        Timestamp = timestamp;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value ?? "null";
        yield return Timestamp;
    }
}
