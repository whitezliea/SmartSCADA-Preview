using SmartScada.Communication.Models;

namespace SmartScada.Communication.Pipeline;

public sealed class QualityNormalizeProcessor : ITagSampleProcessor
{
    public ValueTask<TagSample> ProcessAsync(
        TagSample sample,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(sample);
}
