using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;

namespace SmartScada.Application.UseCases.Alarms;

public sealed class AcknowledgeAlarmUseCase
{
    private readonly IAlarmCommandService alarmService;
    private readonly ILogger<AcknowledgeAlarmUseCase> logger;

    public AcknowledgeAlarmUseCase(
        IAlarmCommandService alarmService,
        ILogger<AcknowledgeAlarmUseCase> logger)
    {
        this.alarmService = alarmService;
        this.logger = logger;
    }

    public async Task<Result> ExecuteAsync(AlarmId alarmId, string acknowledgedBy)
    {
        logger.LogInformation("Acknowledging alarm {AlarmId} by {User}", alarmId, acknowledgedBy);
        return await alarmService.AcknowledgeAlarmAsync(alarmId, acknowledgedBy);
    }
}
