using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Alarms;

public interface IAlarmCommandService
{
    Task<Result<Alarm>> RaiseAlarmAsync(
        string source,
        string alarmCode,
        AlarmLevel level,
        string message,
        string? tagName = null,
        string? deviceId = null);

    Task<Result> AcknowledgeAlarmAsync(AlarmId alarmId, string acknowledgedBy);
    Task<Result> ClearAlarmAsync(AlarmId alarmId);
    Task<Result> SuppressAlarmAsync(AlarmId alarmId);
}
