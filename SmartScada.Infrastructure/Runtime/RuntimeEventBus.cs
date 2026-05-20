using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Runtime;

namespace SmartScada.Infrastructure.Runtime;

public sealed class RuntimeEventBus : IRuntimeEventBus
{
    private readonly ConcurrentDictionary<Type, List<Subscription>> subscriptions = new();
    private readonly ILogger<RuntimeEventBus>? logger;

    public RuntimeEventBus(ILogger<RuntimeEventBus>? logger = null)
    {
        this.logger = logger;
    }

    public async ValueTask PublishAsync<TEvent>(
        TEvent runtimeEvent,
        CancellationToken cancellationToken = default)
        where TEvent : RuntimeEvent
    {
        if (!subscriptions.TryGetValue(typeof(TEvent), out var handlers))
            return;

        Subscription[] snapshot;
        lock (handlers)
            snapshot = handlers.ToArray();

        foreach (var subscription in snapshot)
        {
            try
            {
                await subscription.HandleAsync(runtimeEvent, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Runtime event handler failed for {EventType}", typeof(TEvent).Name);
            }
        }
    }

    public IDisposable Subscribe<TEvent>(
        Func<TEvent, CancellationToken, ValueTask> handler)
        where TEvent : RuntimeEvent
    {
        var eventType = typeof(TEvent);
        var subscription = new Subscription(
            eventType,
            (runtimeEvent, cancellationToken) => handler((TEvent)runtimeEvent, cancellationToken),
            Remove);

        var handlers = subscriptions.GetOrAdd(eventType, _ => new List<Subscription>());
        lock (handlers)
            handlers.Add(subscription);

        return subscription;
    }

    private void Remove(Subscription subscription)
    {
        if (!subscriptions.TryGetValue(subscription.EventType, out var handlers))
            return;

        lock (handlers)
            handlers.Remove(subscription);
    }

    private sealed class Subscription : IDisposable
    {
        private readonly Func<RuntimeEvent, CancellationToken, ValueTask> handler;
        private readonly Action<Subscription> dispose;
        private bool disposed;

        public Subscription(
            Type eventType,
            Func<RuntimeEvent, CancellationToken, ValueTask> handler,
            Action<Subscription> dispose)
        {
            EventType = eventType;
            this.handler = handler;
            this.dispose = dispose;
        }

        public Type EventType { get; }

        public ValueTask HandleAsync(RuntimeEvent runtimeEvent, CancellationToken cancellationToken) =>
            disposed ? ValueTask.CompletedTask : handler(runtimeEvent, cancellationToken);

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            dispose(this);
        }
    }
}
