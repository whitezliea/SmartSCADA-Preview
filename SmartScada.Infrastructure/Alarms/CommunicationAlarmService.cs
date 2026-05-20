using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Domain.Alarms;

namespace SmartScada.Infrastructure.Alarms;

public sealed class CommunicationAlarmService : ICommunicationAlarmService
{
    private readonly IAlarmCommandService alarmCommandService;
    private readonly HashSet<string> raisedDeviceAlarms = new(StringComparer.OrdinalIgnoreCase);
    private readonly object syncRoot = new();

    public CommunicationAlarmService(IAlarmCommandService alarmCommandService)
    {
        this.alarmCommandService = alarmCommandService;
    }

    public async Task EvaluateDeviceAsync(
        string deviceId,
        double failureRate,
        string? lastError,
        CancellationToken cancellationToken = default)
    {
        if (failureRate < 0.2 && string.IsNullOrWhiteSpace(lastError))
            return;

        var alarmCode = $"ALM-COMM-{deviceId}";
        lock (syncRoot)
        {
            if (!raisedDeviceAlarms.Add(alarmCode))
                return;
        }

        await alarmCommandService.RaiseAlarmAsync(
            source: "Communication",
            alarmCode: alarmCode,
            level: failureRate >= 0.5 ? AlarmLevel.Critical : AlarmLevel.Warning,
            message: $"PLC communication abnormal. Device={deviceId}, FailureRate={failureRate:P0}, LastError={lastError ?? "None"}",
            tagName: $"Communication.{deviceId}",
            deviceId: deviceId);
    }
}
