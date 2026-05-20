using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Runtime;

public interface IApplicationStateService
{
    Task<Result> SaveStateAsync(string key, object state);
    Task<T?> LoadStateAsync<T>(string key) where T : class;
    Task ClearStateAsync();
}
