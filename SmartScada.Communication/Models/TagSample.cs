using SmartScada.Communication.Abstractions;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed record TagSample(
    string TagName,
    object? Value,
    TagQuality Quality,
    DateTime Timestamp,
    string DeviceId,
    ProtocolKind Protocol);
