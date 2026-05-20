using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Domain.Alarms;

namespace SmartScada.Infrastructure.Alarms;

public sealed class AlarmNotificationDispatcher : IAlarmNotificationDispatcher
{
    private readonly IRuntimeEventBus runtimeEventBus;
    private readonly IMesUploadQueueService? mesUploadQueueService;

    public AlarmNotificationDispatcher(
        IRuntimeEventBus runtimeEventBus,
        IMesUploadQueueService? mesUploadQueueService = null)
    {
        this.runtimeEventBus = runtimeEventBus;
        this.mesUploadQueueService = mesUploadQueueService;
    }

    public async Task DispatchRaisedAsync(Alarm alarm, CancellationToken cancellationToken = default)
    {
        await runtimeEventBus.PublishAsync(
            new AlarmRaisedEvent(
                alarm.Id.Value,
                alarm.TagName,
                alarm.Level,
                alarm.Message,
                alarm.RaisedAt),
            cancellationToken);

        if (mesUploadQueueService is not null)
        {
            await mesUploadQueueService.EnqueueAsync(
                new MesUploadRequest(
                    "AlarmEvent",
                    "Unknown",
                    alarm.Id.Value,
                    $"{{\"alarmId\":\"{alarm.Id.Value}\",\"tagName\":\"{alarm.TagName}\"}}"),
                cancellationToken);
        }
    }

    public Task DispatchStateChangedAsync(
        Alarm alarm,
        string stateChange,
        CancellationToken cancellationToken = default) =>
        runtimeEventBus.PublishAsync(
            new AlarmStateChangedEvent(
                alarm.Id.Value,
                stateChange,
                DateTime.UtcNow),
            cancellationToken).AsTask();
}
