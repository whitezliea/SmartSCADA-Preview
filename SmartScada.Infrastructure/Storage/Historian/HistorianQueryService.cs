using Microsoft.EntityFrameworkCore;
using SmartScada.Application.Interfaces.History;
using SmartScada.Infrastructure.Storage.Db;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class HistorianQueryService : IHistorianQueryService
{
    private readonly IDbContextFactory<SmartScadaDbContext> dbContextFactory;

    public HistorianQueryService(IDbContextFactory<SmartScadaDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory;
    }

    public async Task<IReadOnlyList<TagHistoryPointDto>> QueryTagHistoryAsync(
        string tagName,
        DateTime from,
        DateTime to,
        int maxPoints = 1000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tagName))
            return Array.Empty<TagHistoryPointDto>();

        if (to < from)
            (from, to) = (to, from);

        var take = Math.Clamp(maxPoints, 1, 10000);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var rows = await dbContext.TagHistories
            .AsNoTracking()
            .Where(x => x.TagName == tagName && x.Timestamp >= from && x.Timestamp <= to)
            .OrderByDescending(x => x.Timestamp)
            .Take(take)
            .Select(x => new TagHistoryPointDto(
                x.TagName,
                x.Value,
                x.Quality,
                x.Timestamp,
                x.ArchiveReason))
            .ToArrayAsync(cancellationToken);

        return rows.OrderBy(x => x.Timestamp).ToArray();
    }
}
