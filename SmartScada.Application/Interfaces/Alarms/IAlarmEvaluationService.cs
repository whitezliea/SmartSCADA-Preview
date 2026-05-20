using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;
using SmartScada.Domain.Tags;

namespace SmartScada.Application.Interfaces.Alarms;

public interface IAlarmEvaluationService
{
    Task<Result> EvaluateTagAsync(Tag tag, CancellationToken cancellationToken = default);
    Task<Result> EvaluateAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Alarm>> GetCurrentAlarmsAsync(CancellationToken cancellationToken = default);
}
