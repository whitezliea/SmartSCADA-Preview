using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Common;

namespace SmartScada.Infrastructure.Storage;

public sealed class LocalStorageService : IApplicationStateService
{
    private readonly Dictionary<string, object> store = new();

    public Task<Result> SaveStateAsync(string key, object state)
    {
        store[key] = state;
        return Task.FromResult(Result.Success());
    }

    public Task<T?> LoadStateAsync<T>(string key) where T : class
    {
        if (store.TryGetValue(key, out var value) && value is T typed)
            return Task.FromResult<T?>(typed);

        return Task.FromResult<T?>(null);
    }

    public Task ClearStateAsync()
    {
        store.Clear();
        return Task.CompletedTask;
    }
}
