using System.Threading.Channels;
using SmartScada.Application.Interfaces.History;
using SmartScada.Domain.Tags;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class HistorianWriteQueue : IHistorianWriter, IHistorianQueueDiagnostics, IAsyncDisposable
{
    private readonly HistorianBatchWriter batchWriter;
    private readonly Channel<TagHistoryPoint> channel;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Task pumpTask;
    private readonly int capacity;
    private int bufferedCount;
    private int droppedCount;
    private DateTime? lastFlushAt;

    public HistorianWriteQueue(HistorianBatchWriter batchWriter, int capacity = 4096)
    {
        this.batchWriter = batchWriter;
        this.capacity = capacity;
        channel = Channel.CreateBounded<TagHistoryPoint>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
        pumpTask = Task.Run(PumpAsync);
    }

    public Task WriteTagAsync(
        string tagName,
        object? value,
        TagQuality quality,
        DateTime timestamp,
        string archiveReason,
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref bufferedCount) >= capacity)
            Interlocked.Increment(ref droppedCount);

        if (channel.Writer.TryWrite(new TagHistoryPoint(tagName, value, quality, timestamp, archiveReason)))
            Interlocked.Increment(ref bufferedCount);

        return Task.CompletedTask;
    }

    public Task<HistorianQueueSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new HistorianQueueSnapshot
        {
            BufferedCount = Math.Max(0, Volatile.Read(ref bufferedCount)),
            DroppedCount = Math.Max(0, Volatile.Read(ref droppedCount)),
            LastFlushAt = lastFlushAt
        });

    private async Task PumpAsync()
    {
        var buffer = new List<TagHistoryPoint>(256);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                while (channel.Reader.TryRead(out var point))
                {
                    Interlocked.Decrement(ref bufferedCount);
                    buffer.Add(point);
                    if (buffer.Count >= 256)
                        await FlushAsync(buffer, cancellation.Token);
                }

                await timer.WaitForNextTickAsync(cancellation.Token);
                await FlushAsync(buffer, cancellation.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            while (channel.Reader.TryRead(out var point))
            {
                Interlocked.Decrement(ref bufferedCount);
                buffer.Add(point);
            }

            await FlushAsync(buffer, CancellationToken.None);
        }
    }

    private async Task FlushAsync(List<TagHistoryPoint> buffer, CancellationToken cancellationToken)
    {
        if (buffer.Count == 0)
            return;

        var batch = buffer.ToArray();
        buffer.Clear();
        await batchWriter.WriteBatchAsync(batch, cancellationToken);
        lastFlushAt = DateTime.UtcNow;
    }

    public async ValueTask DisposeAsync()
    {
        cancellation.Cancel();
        channel.Writer.TryComplete();
        await pumpTask.ConfigureAwait(false);
        cancellation.Dispose();
    }
}
