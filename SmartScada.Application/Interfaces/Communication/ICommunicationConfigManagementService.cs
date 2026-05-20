namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationConfigManagementService
{
    Task<CommunicationConfigValidationResult> ValidateAsync(
        CommunicationConfigSnapshotDto snapshot,
        CancellationToken cancellationToken = default);

    Task<CommunicationConfigOperationResult> ApplyAsync(
        CommunicationConfigSnapshotDto snapshot,
        CancellationToken cancellationToken = default);
}

public sealed record CommunicationConfigValidationResult(
    bool IsValid,
    IReadOnlyList<CommunicationConfigValidationIssue> Issues);

public sealed record CommunicationConfigValidationIssue(
    string Code,
    string Message,
    string Severity,
    string? Target);

public sealed record CommunicationConfigOperationResult(
    bool IsSuccess,
    string Message,
    string? DevicesPath,
    string? TagsPath,
    CommunicationConfigValidationResult Validation);
