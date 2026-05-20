namespace SmartScada.Infrastructure.Configuration;

public sealed class ConfigService
{
    public string? GetSetting(string key) => null;
    public void SetSetting(string key, string value) { }
    public Task SaveAsync() => Task.CompletedTask;
}
