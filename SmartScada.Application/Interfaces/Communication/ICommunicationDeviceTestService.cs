namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationDeviceTestService
{
    Task<CommunicationDeviceTestResult> TestDeviceConnectionAsync(
        string deviceId,
        CancellationToken cancellationToken = default);
}

public sealed record CommunicationDeviceTestResult(
    string DeviceId,
    string Name,
    string Protocol,
    string? Host,
    int? Port,
    bool IsSuccess,
    long ElapsedMs,
    string Message,
    string? ErrorMessage,
    DateTime TestedAt);
