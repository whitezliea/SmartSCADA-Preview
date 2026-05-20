using SmartScada.Domain.Tags;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed record TagHistoryPoint(
    string TagName,
    object? Value,
    TagQuality Quality,
    DateTime Timestamp,
    string ArchiveReason);
