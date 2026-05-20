namespace SmartScada.Infrastructure.Storage.Db;

public sealed class SmartScadaDbOptions
{
    public string ConnectionString { get; init; } = "Data Source=data/smartscada.db";
}
