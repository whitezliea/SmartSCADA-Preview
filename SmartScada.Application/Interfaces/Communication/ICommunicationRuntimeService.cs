namespace SmartScada.Application.Interfaces.Communication;

public interface ICommunicationRuntimeService
{
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    bool IsRunning { get; }
}
