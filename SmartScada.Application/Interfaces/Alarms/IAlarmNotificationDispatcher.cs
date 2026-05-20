using SmartScada.Domain.Alarms;

namespace SmartScada.Application.Interfaces.Alarms;

public interface IAlarmNotificationDispatcher
{
    Task DispatchRaisedAsync(Alarm alarm, CancellationToken cancellationToken = default);
    Task DispatchStateChangedAsync(Alarm alarm, string stateChange, CancellationToken cancellationToken = default);
}
