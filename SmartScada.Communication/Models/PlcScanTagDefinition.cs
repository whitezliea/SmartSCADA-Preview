using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed class PlcScanTagDefinition : ValueObject
{
    public string TagName { get; }
    public DeviceId DeviceId { get; }
    public PlcAddress Address { get; }
    public TagDataType DataType { get; }
    public int ScanRateMs { get; }
    public bool IsWritable { get; }
    public double Scale { get; }
    public double Offset { get; }

    public PlcScanTagDefinition(
        string tagName,
        DeviceId deviceId,
        PlcAddress address,
        TagDataType dataType,
        int scanRateMs,
        bool isWritable,
        double scale = 1,
        double offset = 0)
    {
        if (string.IsNullOrWhiteSpace(tagName))
            throw new ArgumentException("PLC scan tag name is required.", nameof(tagName));
        if (scanRateMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(scanRateMs), "PLC scan rate must be greater than zero.");

        TagName = tagName.Trim();
        DeviceId = deviceId;
        Address = address;
        DataType = dataType;
        ScanRateMs = scanRateMs;
        IsWritable = isWritable;
        Scale = scale;
        Offset = offset;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return TagName.ToUpperInvariant();
        yield return DeviceId;
        yield return Address;
        yield return DataType;
        yield return ScanRateMs;
        yield return IsWritable;
        yield return Scale;
        yield return Offset;
    }
}
