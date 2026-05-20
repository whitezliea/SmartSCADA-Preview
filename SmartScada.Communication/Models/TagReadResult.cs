using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed record TagReadResult(
    string TagName,
    object? Value,
    TagQuality Quality,
    DateTime Timestamp,
    string? Error = null)
{
    public bool IsSuccess => Error is null;
}
