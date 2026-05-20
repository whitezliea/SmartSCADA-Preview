using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public sealed class PlcTagCatalog
{
    private readonly Dictionary<string, PlcScanTagDefinition> tagsByName;

    public PlcTagCatalog(
        PlcOptions options,
        IReadOnlyList<IPlcAddressParser> addressParsers)
    {
        var devicesById = options.Devices
            .Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
            .ToDictionary(x => x.DeviceId, x => x, StringComparer.OrdinalIgnoreCase);

        var definitions = new List<PlcScanTagDefinition>();

        foreach (var tag in options.Tags.Where(x => !string.IsNullOrWhiteSpace(x.Name)))
        {
            if (!devicesById.TryGetValue(tag.DeviceId, out var device))
                continue;

            if (!Enum.TryParse<TagDataType>(tag.DataType, ignoreCase: true, out var dataType))
                continue;

            if (!Enum.TryParse<PlcByteOrder>(tag.ByteOrder, ignoreCase: true, out var byteOrder))
                byteOrder = PlcByteOrder.Default;

            var parser = addressParsers.FirstOrDefault(x => x.CanParse(device.Protocol));
            if (parser is null)
                continue;

            var addressResult = parser.Parse(
                new DeviceId(tag.DeviceId),
                device.Protocol,
                tag.Address,
                dataType,
                tag.DataSize,
                byteOrder);

            if (addressResult.IsFailure || addressResult.Value is null)
                continue;

            definitions.Add(new PlcScanTagDefinition(
                tag.Name,
                new DeviceId(tag.DeviceId),
                addressResult.Value,
                dataType,
                tag.ScanRateMs,
                tag.IsWritable,
                tag.Scale,
                tag.Offset));
        }

        tagsByName = definitions.ToDictionary(x => x.TagName, x => x, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<PlcScanTagDefinition> GetAll() => tagsByName.Values.ToArray();

    public IReadOnlyList<PlcScanTagDefinition> GetByDevice(DeviceId deviceId) =>
        tagsByName.Values.Where(x => x.DeviceId.Equals(deviceId)).ToArray();

    public Result<PlcScanTagDefinition> GetByName(string tagName)
    {
        if (tagsByName.TryGetValue(tagName, out var definition))
            return Result<PlcScanTagDefinition>.Success(definition);

        return Result<PlcScanTagDefinition>.Failure($"PLC tag '{tagName}' is not configured.");
    }
}
