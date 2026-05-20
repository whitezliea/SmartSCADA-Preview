namespace SmartScada.Application.Interfaces.Runtime;

public interface IRuntimeEventBus
{
    ValueTask PublishAsync<TEvent>(
        TEvent runtimeEvent,
        CancellationToken cancellationToken = default)
        where TEvent : RuntimeEvent;

    IDisposable Subscribe<TEvent>(
        Func<TEvent, CancellationToken, ValueTask> handler)
        where TEvent : RuntimeEvent;
}
