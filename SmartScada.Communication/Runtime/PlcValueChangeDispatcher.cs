using System.Threading.Channels;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Runtime;

public sealed class PlcValueChangeDispatcher : IAsyncDisposable
{
    private readonly Channel<Tag> channel;
    private readonly List<Action<Tag>> subscribers = new();
    private readonly object syncRoot = new();
    private readonly CancellationTokenSource cancellation = new();
    private readonly Task pumpTask;

    public PlcValueChangeDispatcher(PlcTagCache tagCache, int capacity = 1024)
    {
        channel = Channel.CreateBounded<Tag>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        tagCache.TagChanged += Enqueue;
        pumpTask = Task.Run(PumpAsync);
    }

    public void Subscribe(Action<Tag> callback)
    {
        lock (syncRoot)
            subscribers.Add(callback);
    }

    public void Unsubscribe(Action<Tag> callback)
    {
        lock (syncRoot)
            subscribers.Remove(callback);
    }

    private void Enqueue(Tag tag) =>
        channel.Writer.TryWrite(tag);

    private async Task PumpAsync()
    {
        try
        {
            await foreach (var tag in channel.Reader.ReadAllAsync(cancellation.Token))
            {
                Action<Tag>[] callbacks;
                lock (syncRoot)
                    callbacks = subscribers.ToArray();

                foreach (var callback in callbacks)
                    callback(tag);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        cancellation.Cancel();
        channel.Writer.TryComplete();
        await pumpTask.ConfigureAwait(false);
        cancellation.Dispose();
    }
}
