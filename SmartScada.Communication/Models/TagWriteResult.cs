using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed record TagWriteResult(
    string TagName,
    object? WrittenValue,
    TagQuality Quality,
    DateTime Timestamp,
    string? Error = null)
{
    public bool IsSuccess => Error is null;
}
