namespace SmartScada.Communication.Runtime;

public sealed class PlcScanScheduler : IAsyncDisposable
{
    private readonly IReadOnlyList<PlcScanGroup> groups;
    private readonly List<Task> runningTasks = new();
    private CancellationTokenSource? cancellation;
    private bool started;

    public PlcScanScheduler(IReadOnlyList<PlcScanGroup> groups)
    {
        this.groups = groups;
    }

    public bool IsRunning => started;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (started)
            return Task.CompletedTask;

        cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        foreach (var group in groups)
            runningTasks.Add(Task.Run(() => RunGroupAsync(group, cancellation.Token), cancellation.Token));

        started = true;
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!started || cancellation is null)
            return;

        cancellation.Cancel();

        try
        {
            await Task.WhenAll(runningTasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        runningTasks.Clear();
        cancellation.Dispose();
        cancellation = null;
        started = false;
    }

    private static async Task RunGroupAsync(PlcScanGroup group, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(group.Definition.ScanRateMs));

        await group.ScanOnceAsync(cancellationToken).ConfigureAwait(false);

        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            await group.ScanOnceAsync(cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync() =>
        await StopAsync().ConfigureAwait(false);
}
