using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;

namespace SmartScada.Communication.Models;

public sealed class PlcScanGroupDefinition : ValueObject
{
    public string Name { get; }
    public DeviceId DeviceId { get; }
    public int ScanRateMs { get; }
    public IReadOnlyList<PlcScanTagDefinition> Tags { get; }

    public PlcScanGroupDefinition(
        string name,
        DeviceId deviceId,
        int scanRateMs,
        IReadOnlyList<PlcScanTagDefinition> tags)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("PLC scan group name is required.", nameof(name));
        if (scanRateMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(scanRateMs), "PLC scan group rate must be greater than zero.");

        Name = name.Trim();
        DeviceId = deviceId;
        ScanRateMs = scanRateMs;
        Tags = tags.ToArray();
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Name.ToUpperInvariant();
        yield return DeviceId;
        yield return ScanRateMs;

        foreach (var tag in Tags.OrderBy(x => x.TagName, StringComparer.OrdinalIgnoreCase))
            yield return tag;
    }
}
