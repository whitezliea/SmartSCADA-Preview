using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public enum PlcByteOrder
{
    Default,
    LittleEndian,
    BigEndian,
    WordSwap,
    ByteSwap,
    WordAndByteSwap
}

public sealed class PlcAddress : ValueObject, IComparable<PlcAddress>
{
    public DeviceId DeviceId { get; }
    public string Protocol { get; }
    public string RawAddress { get; }
    public string Area { get; }
    public int? DbNumber { get; }
    public int Start { get; }
    public int? Bit { get; }
    public ushort DataSize { get; }
    public TagDataType DataType { get; }
    public PlcByteOrder ByteOrder { get; }

    public PlcAddress(
        DeviceId deviceId,
        string protocol,
        string rawAddress,
        string area,
        int? dbNumber,
        int start,
        int? bit,
        ushort dataSize,
        TagDataType dataType,
        PlcByteOrder byteOrder = PlcByteOrder.Default)
    {
        if (string.IsNullOrWhiteSpace(protocol))
            throw new ArgumentException("PLC protocol is required.", nameof(protocol));
        if (string.IsNullOrWhiteSpace(rawAddress))
            throw new ArgumentException("PLC raw address is required.", nameof(rawAddress));
        if (string.IsNullOrWhiteSpace(area))
            throw new ArgumentException("PLC address area is required.", nameof(area));
        if (start < 0)
            throw new ArgumentOutOfRangeException(nameof(start), "PLC address start cannot be negative.");
        if (bit is < 0 or > 63)
            throw new ArgumentOutOfRangeException(nameof(bit), "PLC bit index must be between 0 and 63.");

        DeviceId = deviceId;
        Protocol = protocol.Trim();
        RawAddress = rawAddress.Trim();
        Area = area.Trim();
        DbNumber = dbNumber;
        Start = start;
        Bit = bit;
        DataSize = dataSize;
        DataType = dataType;
        ByteOrder = byteOrder;
    }

    public int CompareTo(PlcAddress? other)
    {
        if (other is null)
            return 1;

        var protocolCompare = string.Compare(Protocol, other.Protocol, StringComparison.OrdinalIgnoreCase);
        if (protocolCompare != 0)
            return protocolCompare;

        var deviceCompare = string.Compare(DeviceId.Value, other.DeviceId.Value, StringComparison.OrdinalIgnoreCase);
        if (deviceCompare != 0)
            return deviceCompare;

        var areaCompare = string.Compare(Area, other.Area, StringComparison.OrdinalIgnoreCase);
        if (areaCompare != 0)
            return areaCompare;

        var dbCompare = Nullable.Compare(DbNumber, other.DbNumber);
        if (dbCompare != 0)
            return dbCompare;

        var startCompare = Start.CompareTo(other.Start);
        if (startCompare != 0)
            return startCompare;

        return Nullable.Compare(Bit, other.Bit);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return DeviceId;
        yield return Protocol.ToUpperInvariant();
        yield return RawAddress.ToUpperInvariant();
        yield return Area.ToUpperInvariant();
        yield return DbNumber ?? -1;
        yield return Start;
        yield return Bit ?? -1;
        yield return DataSize;
        yield return DataType;
        yield return ByteOrder;
    }

    public override string ToString() => $"{Protocol}:{DeviceId}:{RawAddress}";
}
