using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed record TagWriteRequest(
    string TagName,
    string DeviceId,
    string Address,
    object? Value,
    TagDataType DataType = TagDataType.Float64);
