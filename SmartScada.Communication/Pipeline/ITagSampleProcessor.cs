using SmartScada.Communication.Models;

namespace SmartScada.Communication.Pipeline;

public interface ITagSampleProcessor
{
    ValueTask<TagSample> ProcessAsync(
        TagSample sample,
        CancellationToken cancellationToken = default);
}
