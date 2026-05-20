using SmartScada.Domain.Alarms;

namespace SmartScada.Application.Interfaces.Alarms;

public interface IAlarmRuleRepository
{
    Task<IReadOnlyList<AlarmRule>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AlarmRule>> GetByTagAsync(string tagName, CancellationToken cancellationToken = default);
}
