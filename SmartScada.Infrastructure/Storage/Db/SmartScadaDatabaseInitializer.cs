using Microsoft.EntityFrameworkCore;

namespace SmartScada.Infrastructure.Storage.Db;

public sealed class SmartScadaDatabaseInitializer
{
    private readonly IDbContextFactory<SmartScadaDbContext> dbContextFactory;
    private readonly SmartScadaDbOptions options;

    public SmartScadaDatabaseInitializer(
        IDbContextFactory<SmartScadaDbContext> dbContextFactory,
        SmartScadaDbOptions options)
    {
        this.dbContextFactory = dbContextFactory;
        this.options = options;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var dataSourcePrefix = "Data Source=";
        if (options.ConnectionString.StartsWith(dataSourcePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var dbPath = options.ConnectionString[dataSourcePrefix.Length..].Trim();
            var directory = Path.GetDirectoryName(dbPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureMesUploadTaskColumnsAsync(dbContext, cancellationToken);
    }

    private static async Task EnsureMesUploadTaskColumnsAsync(
        SmartScadaDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = dbContext.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info('MesUploadTasks');";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                existingColumns.Add(reader.GetString(1));
        }

        await AddColumnIfMissingAsync(connection, existingColumns, "TaskType", "TEXT NOT NULL DEFAULT 'Unknown'", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "BusinessKey", "TEXT NOT NULL DEFAULT ''", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "PayloadJson", "TEXT NOT NULL DEFAULT '{}'", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "MaxRetryCount", "INTEGER NOT NULL DEFAULT 3", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "LastAttemptAt", "TEXT NULL", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "NextRetryAt", "TEXT NULL", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "DeadLetterAt", "TEXT NULL", cancellationToken);
        await AddColumnIfMissingAsync(connection, existingColumns, "DeadLetterReason", "TEXT NULL", cancellationToken);
        await EnsureMesUploadTaskUniqueIndexAsync(connection, cancellationToken);
    }

    private static async Task EnsureMesUploadTaskUniqueIndexAsync(
        System.Data.Common.DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using (var deduplicate = connection.CreateCommand())
        {
            deduplicate.CommandText = """
                DELETE FROM MesUploadTasks
                WHERE rowid NOT IN (
                    SELECT MAX(rowid)
                    FROM MesUploadTasks
                    GROUP BY TaskType, BusinessKey
                );
                """;
            await deduplicate.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE UNIQUE INDEX IF NOT EXISTS IX_MesUploadTasks_TaskType_BusinessKey
            ON MesUploadTasks(TaskType, BusinessKey);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task AddColumnIfMissingAsync(
        System.Data.Common.DbConnection connection,
        HashSet<string> existingColumns,
        string columnName,
        string columnDefinition,
        CancellationToken cancellationToken)
    {
        if (existingColumns.Contains(columnName))
            return;

        await using var command = connection.CreateCommand();
        command.CommandText = $"ALTER TABLE MesUploadTasks ADD COLUMN {columnName} {columnDefinition};";
        await command.ExecuteNonQueryAsync(cancellationToken);
        existingColumns.Add(columnName);
    }
}
