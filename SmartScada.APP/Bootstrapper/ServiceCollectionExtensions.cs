using CommunityToolkit.Mvvm.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartScada.App.Services.Dialogs;
using SmartScada.App.Services.Navigation;
using SmartScada.App.Services.Toasts;
using SmartScada.App.Services.UiThread;
using SmartScada.App.ViewModels.Dialogs;
using SmartScada.App.ViewModels.Pages.Alarms;
using SmartScada.App.ViewModels.Pages.Dashboard;
using SmartScada.App.ViewModels.Pages.Devices;
using SmartScada.App.ViewModels.Pages.History;
using SmartScada.App.ViewModels.Pages.Logs;
using SmartScada.App.ViewModels.Pages.Mes;
using SmartScada.App.ViewModels.Pages.Settings;
using SmartScada.App.ViewModels.Pages.Simulator;
using SmartScada.App.ViewModels.Pages.Tags;
using SmartScada.App.ViewModels.Pages.Vision;
using SmartScada.App.ViewModels.Shell;
using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.History;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Application.Interfaces.Vision;
using SmartScada.Application.UseCases.Vision;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.DependencyInjection;
using SmartScada.Infrastructure.Configuration;
using SmartScada.Infrastructure.Logging;
using SmartScada.Infrastructure.Mes;
using SmartScada.Infrastructure.Runtime;
using SmartScada.Infrastructure.Storage.Db;
using SmartScada.Infrastructure.Storage.Events;
using SmartScada.Infrastructure.Storage.Historian;
using SmartScada.Infrastructure.Storage.Logs;
using SmartScada.Infrastructure.Storage.Mes;
using SmartScada.Infrastructure.Alarms;
using SmartScada.Simulator.MesSimulator;
using SmartScada.Simulator.PlcSimulator;
using SmartScada.Simulator.Runtime;
using SmartScada.Simulator.TestData;
using SmartScada.Simulator.VisionSimulator;

namespace SmartScada.App.Bootstrapper;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var dbOptions = new SmartScadaDbOptions
        {
            ConnectionString = configuration.GetSection("Database")["ConnectionString"]
                ?? "Data Source=data/smartscada.db"
        };

        services.AddSingleton(dbOptions);
        services.AddDbContextFactory<SmartScadaDbContext>(options =>
            options.UseSqlite(dbOptions.ConnectionString));

        services.AddSingleton<SmartScadaDatabaseInitializer>();
        services.AddSingleton<SystemLogRepository>();
        services.AddSingleton<OperationAuditRepository>();
        services.AddSingleton<EventHistoryWriter>();
        services.AddSingleton<IMesUploadTaskRepository, SqliteMesUploadTaskRepository>();
        services.AddSingleton<HistorianBatchWriter>();
        services.AddSingleton(_ => configuration.GetSection("Historian").Get<HistorianOptions>() ?? new HistorianOptions());
        services.AddSingleton(sp => new ArchivePolicyEvaluator(
            sp.GetRequiredService<HistorianOptions>().BuildPolicies()));
        services.AddSingleton(sp => new HistorianWriteQueue(
            sp.GetRequiredService<HistorianBatchWriter>(),
            sp.GetRequiredService<HistorianOptions>().QueueCapacity));
        services.AddSingleton<IHistorianWriter>(sp => sp.GetRequiredService<HistorianWriteQueue>());
        services.AddSingleton<IHistorianQueueDiagnostics>(sp => sp.GetRequiredService<HistorianWriteQueue>());
        services.AddSingleton<IHistorianQueryService, HistorianQueryService>();
        services.AddSingleton<TagHistorySubscriber>();

        return services;
    }

    /// <summary>
    /// 初始化日志服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddLoggerService(this IServiceCollection services)
    {
        // ═══════════════════════════════════════════
        // 日志服务 (最先注册，其他服务可能依赖)
        // ═══════════════════════════════════════════
        /*
         设计要点：使用"先注册具体类，再用工厂委托转发接口"的模式。
            这保证了 AppRuntimeLogService 在整个 AppDomain 中只有一个实例，
            两个接口指向同一个对象。内存缓冲区和 Serilog 配置都是唯一的
         */
        services.AddSingleton<AppRuntimeLogService>();        // 具体类
        services.AddSingleton<IAppRuntimeLogService>(         // 写接口
            sp => sp.GetRequiredService<AppRuntimeLogService>());
        services.AddSingleton<ILogQueryService>(              // 读接口
            sp => sp.GetRequiredService<AppRuntimeLogService>());
        return services;
    }

    /// <summary>
    /// 初始化UI服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    { 
        // Messenger
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        // Navigation
        services.AddSingleton<NavigationStore>();
        services.AddSingleton<INavigationService, NavigationService>();

        // Dialogs
        services.AddSingleton<DialogStore>();
        services.AddSingleton<IDialogService, DialogService>();

        // Toasts
        services.AddSingleton<ToastStore>();
        services.AddSingleton<IToastService, ToastService>();

        // UI Thread
        services.AddSingleton<IDispatcherService, DispatcherService>();

        // Shell ViewModels (Singleton)
        services.AddSingleton<MainShellViewModel>();
        services.AddSingleton<TopStatusBarViewModel>();
        services.AddSingleton<NavigationBarViewModel>();
        services.AddSingleton<BottomMessageBarViewModel>();

        // Page ViewModels (Transient)
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<DeviceMonitorViewModel>();
        services.AddTransient<TagMonitorViewModel>();
        services.AddTransient<AlarmCenterViewModel>();
        services.AddTransient<VisionViewModel>();
        services.AddTransient<MesIntegrationViewModel>();
        services.AddTransient<LogsViewModel>();
        services.AddTransient<SimulatorViewModel>();    //Transient，每次导航获得新实例
        services.AddTransient<TrendHistoryViewModel>();
        services.AddTransient<SettingsShellViewModel>();

        // Dialog ViewModels (Transient)
        services.AddTransient<ConfirmDialogViewModel>();
        services.AddTransient<MessageDialogViewModel>();
        services.AddTransient<AlarmDialogViewModel>();
        services.AddTransient<InputDialogViewModel>();

        return services;
    }

    /// <summary>
    /// 添加基础服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Runtime DI 注册
        services.AddSingleton<IRuntimeEventBus, RuntimeEventBus>();
        services.AddSingleton<CommunicationConfigFileStore>();
        services.AddSingleton<ICommunicationConfigQueryService, CommunicationConfigQueryService>();
        services.AddSingleton<ICommunicationConfigManagementService, CommunicationConfigManagementService>();
        services.AddSingleton<MesHttpService>();
        services.AddSingleton<IMesUploadQueueService, MesUploadQueueService>();
        services.AddSingleton<IMesUploadQueueDiagnostics>(sp => (MesUploadQueueService)sp.GetRequiredService<IMesUploadQueueService>());
        services.AddSingleton<MesUploadWorker>();
        return services;
    }

    public static IServiceCollection AddRuntimeMode(
        this IServiceCollection services,
        IConfiguration configuration,
        RuntimeOptions runtimeOptions,
        CommunicationOptions? communicationOptions = null)
    {
        services.AddSingleton(runtimeOptions);

        if (runtimeOptions.IsRealPlc)
        {
            services.AddAlarmServices(seedInitialAlarms: false);
            services.AddSingleton<ICommunicationAlarmService, CommunicationAlarmService>();
            services.AddCommunication(communicationOptions ?? new CommunicationOptions());
            services.AddSingleton<ISimulatorConnectionControlService, RealModeSimulatorConnectionControlService>();
            services.AddSingleton<IMesApplicationService>(sp => sp.GetRequiredService<MesHttpService>());
            services.AddSingleton<VisionSimulatorService>();
            services.AddSingleton<IVisionApplicationService>(sp => sp.GetRequiredService<VisionSimulatorService>());
            services.AddSingleton<IInspectionResultWorkflowService, HandleInspectionResultUseCase>();
            services.AddSingleton<ISystemRuntimeService, SystemRuntimeService>();
            services.AddSingleton<IProductionContextService, SimulatedProductionContextService>();
            return services;
        }

        services.AddSimulator();

        return services;
    }

    public static IServiceCollection AddAlarmServices(
        this IServiceCollection services,
        bool seedInitialAlarms)
    {
        services.AddSingleton<IAlarmRuleRepository>(_ => new InMemoryAlarmRuleRepository(DemoAlarmRuleSeed.CreateRules()));
        if (seedInitialAlarms)
        {
            services.AddSingleton(sp =>
            {
                var store = new AlarmStateStore();
                store.Seed(DemoAlarmSeed.CreateInitialAlarms());
                return store;
            });
        }
        else
        {
            services.AddSingleton<AlarmStateStore>();
        }

        services.AddSingleton<AlarmHistoryWriter>();
        services.AddSingleton<IAlarmNotificationDispatcher, AlarmNotificationDispatcher>();
        services.AddSingleton<AlarmEvaluationService>();
        services.AddSingleton<IAlarmEvaluationService>(sp => sp.GetRequiredService<AlarmEvaluationService>());
        services.AddSingleton<IAlarmQueryService>(sp => sp.GetRequiredService<AlarmEvaluationService>());
        services.AddSingleton<IAlarmCommandService>(sp => sp.GetRequiredService<AlarmEvaluationService>());
        return services;
    }

    /// <summary>
    /// 添加模拟器服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddSimulator(this IServiceCollection services)
    {
        // 注册模拟器 --》 把多个接口都面向一个对象
        /*
         * 先注册一个具体的 PlcSimulatorService 实例
            -> ITagQueryService 指向它
            -> ITagWriteService 指向它
            -> IDeviceQueryService 指向它
            -> IDeviceCommandService 指向它
         */
        services.AddSingleton<PlcSimulatorService>();
        services.AddSingleton<ITagQueryService>(sp => sp.GetRequiredService<PlcSimulatorService>());
        services.AddSingleton<ITagWriteService>(sp => sp.GetRequiredService<PlcSimulatorService>());
        services.AddSingleton<ITagSubscriptionService>(sp => sp.GetRequiredService<PlcSimulatorService>());
        services.AddSingleton<IDeviceQueryService>(sp => sp.GetRequiredService<PlcSimulatorService>());
        services.AddSingleton<IDeviceCommandService>(sp => sp.GetRequiredService<PlcSimulatorService>());

        services.AddSingleton<MesSimulatorService>();
        services.AddSingleton<IMesApplicationService>(sp => sp.GetRequiredService<MesSimulatorService>());

        services.AddSingleton<VisionSimulatorService>();
        services.AddSingleton<IVisionApplicationService>(sp => sp.GetRequiredService<VisionSimulatorService>());
        services.AddSingleton<IInspectionResultWorkflowService, HandleInspectionResultUseCase>();

        services.AddSingleton<ISimulatorControlService, SimulatorControlService>();
        services.AddSingleton<ISimulatorConnectionControlService, SimulatorConnectionControlService>();
        services.AddSingleton<ICommunicationDeviceTestService, SimulatedCommunicationDeviceTestService>();
        services.AddSingleton<ISimulatorRuntimeLoopService, SimulatorRuntimeLoopService>();
        services.AddSingleton<ISimulatorScenarioScriptRunner, SimulatorScenarioScriptRunner>();
        services.AddSingleton<ISystemRuntimeService, SimulatedSystemRuntimeService>();
        services.AddSingleton<ICommunicationHealthService, SimulatedCommunicationHealthService>();
        services.AddSingleton<IProductionContextService, SimulatedProductionContextService>();

        services.AddAlarmServices(seedInitialAlarms: true);
        return services;
    }
}
