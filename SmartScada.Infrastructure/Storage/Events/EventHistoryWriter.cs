using Microsoft.EntityFrameworkCore;
using SmartScada.Infrastructure.Storage.Db;
using SmartScada.Infrastructure.Storage.Db.Entities;

namespace SmartScada.Infrastructure.Storage.Events;

public sealed class EventHistoryWriter
{
    private readonly IDbContextFactory<SmartScadaDbContext> dbContextFactory;

    public EventHistoryWriter(IDbContextFactory<SmartScadaDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory;
    }

    public async Task AppendAsync(
        string eventType,
        string source,
        string message,
        string? businessKey = null,
        string? severity = null,
        string? payloadJson = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        dbContext.EventHistories.Add(new EventHistoryEntity
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            Source = source,
            BusinessKey = businessKey,
            Severity = severity,
            Message = message,
            PayloadJson = payloadJson,
            Timestamp = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
