using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPollingProtocolAdapter : ICommunicationAdapter
{
    Task<IReadOnlyList<TagReadResult>> ReadAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default);
}
