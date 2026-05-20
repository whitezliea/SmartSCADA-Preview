using SmartScada.Domain.Mes;

namespace SmartScada.Application.Interfaces.Mes;

public interface IMesUploadTaskRepository
{
    Task UpsertAsync(MesUploadTask task, CancellationToken cancellationToken = default);
    Task<MesUploadTask?> GetByBusinessKeyAsync(
        string taskType,
        string businessKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MesUploadTask>> GetRecentAsync(int count = 200, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MesUploadTask>> GetDueTasksAsync(
        DateTime now,
        int count = 100,
        CancellationToken cancellationToken = default);
}
