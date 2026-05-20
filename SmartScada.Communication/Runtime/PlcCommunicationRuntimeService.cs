using SmartScada.Application.Interfaces.Communication;

namespace SmartScada.Communication.Runtime;

public sealed class PlcCommunicationRuntimeService : ICommunicationRuntimeService
{
    private readonly PlcScanScheduler scanScheduler;

    public PlcCommunicationRuntimeService(PlcScanScheduler scanScheduler)
    {
        this.scanScheduler = scanScheduler;
    }

    public bool IsRunning => scanScheduler.IsRunning;

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        scanScheduler.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        scanScheduler.StopAsync();
}
