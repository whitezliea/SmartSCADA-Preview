namespace SmartScada.Application.Interfaces.History;

public sealed record TagHistoryPointDto(
    string TagName,
    string? Value,
    string Quality,
    DateTime Timestamp,
    string ArchiveReason);
