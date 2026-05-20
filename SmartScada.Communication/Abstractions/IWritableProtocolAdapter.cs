using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IWritableProtocolAdapter : ICommunicationAdapter
{
    Task<TagWriteResult> WriteAsync(
        TagWriteRequest request,
        CancellationToken cancellationToken = default);
}
