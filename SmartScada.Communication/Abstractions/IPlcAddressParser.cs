using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPlcAddressParser
{
    bool CanParse(string protocol);

    Result<PlcAddress> Parse(
        DeviceId deviceId,
        string protocol,
        string rawAddress,
        TagDataType dataType,
        ushort dataSize = 0,
        PlcByteOrder byteOrder = PlcByteOrder.Default);

    string Format(PlcAddress address);
}
