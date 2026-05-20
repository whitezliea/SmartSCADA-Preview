using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Logs;

namespace SmartScada.Infrastructure.Logging;

// not used !!!
public sealed class LogService : ILogQueryService
{
    public Task<IReadOnlyList<SystemLog>> GetRecentLogsAsync(int count = 100) =>
        Task.FromResult<IReadOnlyList<SystemLog>>(Array.Empty<SystemLog>());

    public Task<IReadOnlyList<SystemLog>> GetLogsByLevelAsync(LogLevel level, int count = 100) =>
        Task.FromResult<IReadOnlyList<SystemLog>>(Array.Empty<SystemLog>());

    public Task<IReadOnlyList<SystemLog>> GetLogsByModuleAsync(LogModule module, int count = 100) =>
        Task.FromResult<IReadOnlyList<SystemLog>>(Array.Empty<SystemLog>());
}
