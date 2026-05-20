using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Modbus;

public sealed class ModbusAddressParser : IPlcAddressParser
{
    public bool CanParse(string protocol) =>
        string.Equals(protocol, "ModbusTcp", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(protocol, "Modbus", StringComparison.OrdinalIgnoreCase);

    public Result<PlcAddress> Parse(
        DeviceId deviceId,
        string protocol,
        string rawAddress,
        TagDataType dataType,
        ushort dataSize = 0,
        PlcByteOrder byteOrder = PlcByteOrder.Default)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
            return Result<PlcAddress>.Failure("Modbus address is required.");

        var address = rawAddress.Trim();
        var unitId = 1;
        var separator = address.IndexOf(':', StringComparison.Ordinal);

        if (separator > 0)
        {
            if (!int.TryParse(address[..separator], out unitId) || unitId is < 0 or > 247)
                return Result<PlcAddress>.Failure($"Invalid Modbus unit id in address '{rawAddress}'.");

            address = address[(separator + 1)..];
        }

        var bit = default(int?);
        var bitSeparator = address.IndexOf('.', StringComparison.Ordinal);
        if (bitSeparator > 0)
        {
            if (!int.TryParse(address[(bitSeparator + 1)..], out var parsedBit) || parsedBit is < 0 or > 15)
                return Result<PlcAddress>.Failure($"Invalid Modbus bit index in address '{rawAddress}'.");

            bit = parsedBit;
            address = address[..bitSeparator];
        }

        if (address.Length < 2 || !int.TryParse(address, out var numericAddress))
            return Result<PlcAddress>.Failure($"Invalid Modbus address '{rawAddress}'.");

        var first = address[0];
        var area = first switch
        {
            '0' => ModbusArea.Coil,
            '1' => ModbusArea.DiscreteInput,
            '3' => ModbusArea.InputRegister,
            '4' => ModbusArea.HoldingRegister,
            _ => null
        };

        if (area is null)
            return Result<PlcAddress>.Failure($"Unsupported Modbus address area '{first}' in '{rawAddress}'.");

        var start = first is '0' or '1'
            ? numericAddress - (first - '0') * 10000 - 1
            : int.Parse(address[1..]) - 1;

        if (start < 0)
            return Result<PlcAddress>.Failure($"Modbus address start cannot be negative in '{rawAddress}'.");

        var size = dataSize > 0 ? dataSize : GetDefaultRegisterSize(dataType);

        return Result<PlcAddress>.Success(new PlcAddress(
            deviceId,
            protocol,
            rawAddress,
            area,
            unitId,
            start,
            bit,
            size,
            dataType,
            byteOrder));
    }

    public string Format(PlcAddress address) => address.RawAddress;

    private static ushort GetDefaultRegisterSize(TagDataType dataType) =>
        dataType switch
        {
            TagDataType.Bool => 1,
            TagDataType.Int16 => 1,
            TagDataType.Int32 => 2,
            TagDataType.Float32 => 2,
            TagDataType.Float64 => 4,
            TagDataType.String => 1,
            TagDataType.DateTime => 4,
            _ => 1
        };
}

internal static class ModbusArea
{
    public const string Coil = "Coil";
    public const string DiscreteInput = "DiscreteInput";
    public const string HoldingRegister = "HoldingRegister";
    public const string InputRegister = "InputRegister";
}
