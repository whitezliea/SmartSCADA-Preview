using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface ITagSampleSink
{
    ValueTask PublishAsync(
        TagSample sample,
        CancellationToken cancellationToken = default);
}
