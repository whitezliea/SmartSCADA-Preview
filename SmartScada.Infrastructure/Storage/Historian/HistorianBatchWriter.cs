using Microsoft.EntityFrameworkCore;
using SmartScada.Infrastructure.Storage.Db;
using SmartScada.Infrastructure.Storage.Db.Entities;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class HistorianBatchWriter
{
    private readonly IDbContextFactory<SmartScadaDbContext> dbContextFactory;

    public HistorianBatchWriter(IDbContextFactory<SmartScadaDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory;
    }

    public async Task WriteBatchAsync(
        IReadOnlyList<TagHistoryPoint> points,
        CancellationToken cancellationToken = default)
    {
        if (points.Count == 0)
            return;

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        dbContext.TagHistories.AddRange(points.Select(x => new TagHistoryEntity
        {
            Id = Guid.NewGuid(),
            TagName = x.TagName,
            Value = Convert.ToString(x.Value),
            Quality = x.Quality.ToString(),
            Timestamp = x.Timestamp,
            ArchiveReason = x.ArchiveReason
        }));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
