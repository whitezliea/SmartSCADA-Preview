using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Communication.Pipeline;

namespace SmartScada.Communication.Runtime;

public sealed class TagIngestionPipeline : ITagSampleSink
{
    private readonly IReadOnlyList<ITagSampleProcessor> processors;
    private readonly PlcTagCache tagCache;

    public TagIngestionPipeline(
        IEnumerable<ITagSampleProcessor> processors,
        PlcTagCache tagCache)
    {
        this.processors = processors.ToArray();
        this.tagCache = tagCache;
    }

    public async ValueTask PublishAsync(
        TagSample sample,
        CancellationToken cancellationToken = default)
    {
        var current = sample;

        foreach (var processor in processors)
            current = await processor.ProcessAsync(current, cancellationToken);

        tagCache.Update(current);
    }
}
