using SmartScada.Application.Interfaces.Mes;

namespace SmartScada.Infrastructure.Mes;

public sealed class MesUploadWorker : IAsyncDisposable
{
    private readonly IMesUploadQueueService uploadQueueService;
    private readonly CancellationTokenSource cancellation = new();
    private Task? workerTask;

    public MesUploadWorker(IMesUploadQueueService uploadQueueService)
    {
        this.uploadQueueService = uploadQueueService;
    }

    public void Start()
    {
        workerTask ??= Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellation.Token))
                await uploadQueueService.RetryPendingAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        cancellation.Cancel();
        if (workerTask is not null)
            await workerTask.ConfigureAwait(false);

        cancellation.Dispose();
    }
}
