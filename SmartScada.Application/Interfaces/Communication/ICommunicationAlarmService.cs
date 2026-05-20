namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationAlarmService
{
    Task EvaluateDeviceAsync(
        string deviceId,
        double failureRate,
        string? lastError,
        CancellationToken cancellationToken = default);
}
