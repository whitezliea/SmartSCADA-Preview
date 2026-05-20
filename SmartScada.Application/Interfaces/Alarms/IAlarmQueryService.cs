using SmartScada.Domain.Alarms;

namespace SmartScada.Application.Interfaces.Alarms;

public interface IAlarmQueryService
{
    Task<IReadOnlyList<Alarm>> GetAllAlarmsAsync();
    Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync();
    Task<Alarm?> GetAlarmAsync(AlarmId alarmId);
}
