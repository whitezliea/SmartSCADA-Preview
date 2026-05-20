using SmartScada.Application.Interfaces.Tags;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class TagHistorySubscriber
{
    private readonly ITagSubscriptionService tagSubscriptionService;
    private readonly IHistorianWriter historianWriter;
    private readonly ArchivePolicyEvaluator archivePolicyEvaluator;
    private readonly HistorianOptions options;
    private bool started;

    public TagHistorySubscriber(
        ITagSubscriptionService tagSubscriptionService,
        IHistorianWriter historianWriter,
        ArchivePolicyEvaluator archivePolicyEvaluator,
        HistorianOptions options)
    {
        this.tagSubscriptionService = tagSubscriptionService;
        this.historianWriter = historianWriter;
        this.archivePolicyEvaluator = archivePolicyEvaluator;
        this.options = options;
    }

    public async Task StartAsync(IReadOnlyList<string> tagNames)
    {
        if (!options.Enabled || started || tagNames.Count == 0)
            return;

        await tagSubscriptionService.SubscribeAsync(tagNames, tag =>
        {
            if (!archivePolicyEvaluator.ShouldArchive(tag, out var reason))
                return;

            _ = historianWriter.WriteTagAsync(
                tag.Name,
                tag.CurrentValue.Value,
                tag.Quality,
                tag.CurrentValue.Timestamp,
                reason);
        });

        started = true;
    }
}
