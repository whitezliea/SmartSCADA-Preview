using Microsoft.EntityFrameworkCore;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Domain.Mes;
using SmartScada.Infrastructure.Storage.Db;
using SmartScada.Infrastructure.Storage.Db.Entities;

namespace SmartScada.Infrastructure.Storage.Mes;

public sealed class SqliteMesUploadTaskRepository : IMesUploadTaskRepository
{
    private readonly IDbContextFactory<SmartScadaDbContext> dbContextFactory;

    public SqliteMesUploadTaskRepository(IDbContextFactory<SmartScadaDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory;
    }

    public async Task UpsertAsync(MesUploadTask task, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await dbContext.MesUploadTasks
            .FirstOrDefaultAsync(
                x => x.TaskType == task.TaskType && x.BusinessKey == task.BusinessKey,
                cancellationToken);

        if (entity is null)
        {
            dbContext.MesUploadTasks.Add(ToEntity(task));
        }
        else
        {
            if (entity.Status == MesUploadStatus.Success.ToString() &&
                task.Status != MesUploadStatus.Success)
            {
                return;
            }

            entity.Id = task.Id;
            entity.WorkOrderNo = task.WorkOrderNo;
            entity.TaskType = task.TaskType;
            entity.BusinessKey = task.BusinessKey;
            entity.PayloadJson = task.PayloadJson;
            entity.Status = task.Status.ToString();
            entity.RetryCount = task.RetryCount;
            entity.MaxRetryCount = task.MaxRetryCount;
            entity.LastAttemptAt = task.LastAttemptAt;
            entity.NextRetryAt = task.NextRetryAt;
            entity.CompletedAt = task.CompletedAt;
            entity.DeadLetterAt = task.DeadLetterAt;
            entity.DeadLetterReason = task.DeadLetterReason;
            entity.ErrorMessage = task.ErrorMessage;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MesUploadTask>> GetRecentAsync(int count = 200, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await dbContext.MesUploadTasks
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Take(count)
            .ToArrayAsync(cancellationToken);

        return entities.Select(ToDomain).ToArray();
    }

    public async Task<MesUploadTask?> GetByBusinessKeyAsync(
        string taskType,
        string businessKey,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await dbContext.MesUploadTasks
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.TaskType == taskType && x.BusinessKey == businessKey,
                cancellationToken);

        return entity is null ? null : ToDomain(entity);
    }

    public async Task<IReadOnlyList<MesUploadTask>> GetDueTasksAsync(
        DateTime now,
        int count = 100,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(count, 1, 1000);
        var retryableStatuses = new[]
        {
            MesUploadStatus.Pending.ToString(),
            MesUploadStatus.Failed.ToString(),
            MesUploadStatus.Retrying.ToString()
        };

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await dbContext.MesUploadTasks
            .AsNoTracking()
            .Where(x => retryableStatuses.Contains(x.Status) &&
                        (x.NextRetryAt == null || x.NextRetryAt <= now))
            .OrderBy(x => x.CreatedAt)
            .Take(take)
            .ToArrayAsync(cancellationToken);

        return entities.Select(ToDomain).ToArray();
    }

    private static MesUploadTaskEntity ToEntity(MesUploadTask task) =>
        new()
        {
            Id = task.Id,
            WorkOrderNo = task.WorkOrderNo,
            TaskType = task.TaskType,
            BusinessKey = task.BusinessKey,
            PayloadJson = task.PayloadJson,
            Status = task.Status.ToString(),
            RetryCount = task.RetryCount,
            MaxRetryCount = task.MaxRetryCount,
            CreatedAt = task.CreatedAt,
            LastAttemptAt = task.LastAttemptAt,
            NextRetryAt = task.NextRetryAt,
            CompletedAt = task.CompletedAt,
            DeadLetterAt = task.DeadLetterAt,
            DeadLetterReason = task.DeadLetterReason,
            ErrorMessage = task.ErrorMessage
        };

    private static MesUploadTask ToDomain(MesUploadTaskEntity entity)
    {
        var status = Enum.TryParse<MesUploadStatus>(entity.Status, out var parsedStatus)
            ? parsedStatus
            : MesUploadStatus.Pending;

        return new MesUploadTask(
            entity.Id,
            entity.WorkOrderNo,
            string.IsNullOrWhiteSpace(entity.TaskType) ? "Unknown" : entity.TaskType,
            string.IsNullOrWhiteSpace(entity.BusinessKey) ? entity.Id : entity.BusinessKey,
            string.IsNullOrWhiteSpace(entity.PayloadJson) ? "{}" : entity.PayloadJson,
            status,
            entity.RetryCount,
            entity.MaxRetryCount <= 0 ? 3 : entity.MaxRetryCount,
            entity.CreatedAt,
            entity.LastAttemptAt,
            entity.NextRetryAt,
            entity.CompletedAt,
            entity.DeadLetterAt,
            entity.DeadLetterReason,
            entity.ErrorMessage);
    }
}
