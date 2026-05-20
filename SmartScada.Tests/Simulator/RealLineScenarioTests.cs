using System.Runtime.CompilerServices;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.UseCases.Vision;
using SmartScada.Domain.Logs;
using SmartScada.Domain.Mes;
using SmartScada.Infrastructure.Alarms;
using SmartScada.Infrastructure.Mes;
using SmartScada.Infrastructure.Runtime;
using SmartScada.Simulator.MesSimulator;
using SmartScada.Simulator.PlcSimulator;
using SmartScada.Simulator.Runtime;
using SmartScada.Simulator.VisionSimulator;

namespace SmartScada.Tests.Simulator;

public sealed class RealLineScenarioTests
{
    [Fact]
    public async Task TenProducts_FifthNg_ShouldPassScenarioChecks()
    {
        var mesRepository = new InMemoryMesUploadTaskRepository();
        var eventBus = new RuntimeEventBus();
        var plcSimulator = new PlcSimulatorService(eventBus);
        var mesSimulator = new MesSimulatorService(mesRepository);
        var productionContext = new SimulatedProductionContextService();
        var alarmStore = new AlarmStateStore();
        var alarmService = new AlarmEvaluationService(
            new InMemoryAlarmRuleRepository(Array.Empty<SmartScada.Domain.Alarms.AlarmRule>()),
            plcSimulator,
            alarmStore,
            new AlarmHistoryWriter());
        var mesQueue = new MesUploadQueueService(mesRepository, mesSimulator, eventBus);
        var workflow = new HandleInspectionResultUseCase(
            productionContext,
            mesQueue,
            alarmService,
            new NoopAppRuntimeLogService());
        var runner = new SimulatorScenarioScriptRunner(
            plcSimulator,
            mesSimulator,
            productionContext,
            workflow,
            alarmService,
            alarmService,
            mesRepository);

        var result = await runner.RunTenProductsFifthNgAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.True(
            result.Value!.Passed,
            string.Join(Environment.NewLine, result.Value.Checks.Select(x =>
                $"{x.Name}: expected {x.Expected}, actual {x.Actual}")));
    }

    private sealed class InMemoryMesUploadTaskRepository : IMesUploadTaskRepository
    {
        private readonly object syncRoot = new();
        private readonly Dictionary<string, MesUploadTask> tasks = new(StringComparer.OrdinalIgnoreCase);

        public Task UpsertAsync(MesUploadTask task, CancellationToken cancellationToken = default)
        {
            lock (syncRoot)
                tasks[task.Id] = task;

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<MesUploadTask>> GetRecentAsync(
            int count = 200,
            CancellationToken cancellationToken = default)
        {
            lock (syncRoot)
            {
                return Task.FromResult<IReadOnlyList<MesUploadTask>>(
                    tasks.Values
                        .OrderByDescending(x => x.CreatedAt)
                        .Take(count)
                        .ToArray());
            }
        }

        public Task<MesUploadTask?> GetByBusinessKeyAsync(
            string taskType,
            string businessKey,
            CancellationToken cancellationToken = default)
        {
            lock (syncRoot)
            {
                return Task.FromResult(tasks.Values.FirstOrDefault(x =>
                    x.TaskType == taskType &&
                    x.BusinessKey == businessKey));
            }
        }

        public Task<IReadOnlyList<MesUploadTask>> GetDueTasksAsync(
            DateTime now,
            int count = 100,
            CancellationToken cancellationToken = default)
        {
            lock (syncRoot)
            {
                return Task.FromResult<IReadOnlyList<MesUploadTask>>(
                    tasks.Values
                        .Where(x => x.IsDueForRetry(now))
                        .OrderBy(x => x.CreatedAt)
                        .Take(count)
                        .ToArray());
            }
        }
    }

    private sealed class NoopAppRuntimeLogService : IAppRuntimeLogService
    {
        public void Log(
            LogLevel level,
            LogModule module,
            string message,
            string? details = null,
            Exception? exception = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }

        public void LogDebug(
            LogModule module,
            string message,
            string? details = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }

        public void LogInfo(
            LogModule module,
            string message,
            string? details = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }

        public void LogWarning(
            LogModule module,
            string message,
            string? details = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }

        public void LogError(
            LogModule module,
            string message,
            Exception? exception = null,
            string? details = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }

        public void LogFatal(
            LogModule module,
            string message,
            Exception? exception = null,
            string? details = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
        }
    }
}
