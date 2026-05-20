using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed record TagReadRequest(
    string TagName,
    string DeviceId,
    string Address,
    TagDataType DataType);
