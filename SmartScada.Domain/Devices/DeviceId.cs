using SmartScada.Domain.Common;

namespace SmartScada.Domain.Devices;

public sealed class DeviceId : ValueObject
{
    public string Value { get; }

    public DeviceId(string value)
    {
        Value = value;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
