using SmartScada.Domain.Common;

namespace SmartScada.Domain.Tags;

public sealed class TagId : ValueObject
{
    public string Value { get; }

    public TagId(string value)
    {
        Value = value;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
