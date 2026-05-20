using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface ISubscriptionProtocolAdapter : ICommunicationAdapter
{
    Task SubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        ITagSampleSink sink,
        CancellationToken cancellationToken = default);

    Task UnsubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default);
}
