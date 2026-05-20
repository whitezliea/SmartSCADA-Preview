using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Mes;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Simulator;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Logs;
using SmartScada.Infrastructure.Mes;
using SmartScada.Infrastructure.Storage.Db;
using SmartScada.Infrastructure.Storage.Historian;
using SmartScada.Communication.Configuration;

namespace SmartScada.App.Bootstrapper;

public sealed class RuntimeHostFactory
{
    public async Task<IHost> BuildAsync(
        StartupRuntimeSelection selection,
        Func<StartupProgressUpdate, Task> progress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(progress);

        IHost? host = null;

        try
        {
            await progress(new StartupProgressUpdate(0, "读取基础配置 appsettings.json", 10));

            var baseConfiguration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile(selection.BaseConfigurationPath, optional: false, reloadOnChange: false)
                .Build();
            CommunicationOptions? communicationOptions = null;

            if (selection.IsRealPlc)
            {
                await progress(new StartupProgressUpdate(1, "读取真实通信配置 devices.json / tags.json", 18));
                var loadResult = new CommunicationConfigurationLoader(baseConfiguration).Load();
                communicationOptions = loadResult.Options;
            }

            var runtimeOptions = selection.ToRuntimeOptions();
            await progress(new StartupProgressUpdate(
                selection.IsRealPlc ? 2 : 1,
                $"创建内存运行模式 {runtimeOptions.Mode}",
                selection.IsRealPlc ? 26 : 22));

            await progress(new StartupProgressUpdate(
                selection.IsRealPlc ? 3 : 2,
                selection.IsRealPlc ? "构建 Communication DI 容器" : "构建 Simulation DI 容器",
                selection.IsRealPlc ? 38 : 35));

            host = Host.CreateDefaultBuilder()
                .UseSerilog((context, configuration) =>
                {
                    configuration.ReadFrom.Configuration(context.Configuration);
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddPersistence(context.Configuration);
                    services.AddLoggerService();
                    services.AddPresentation();
                    services.AddInfrastructure();
                    services.AddRuntimeMode(context.Configuration, runtimeOptions, communicationOptions);
                })
                .Build();

            await progress(new StartupProgressUpdate(
                selection.IsRealPlc ? 4 : 3,
                selection.IsRealPlc ? "验证 Communication 关键服务" : "验证 Simulator 关键服务",
                selection.IsRealPlc ? 48 : 48));
            VerifyRequiredServices(host.Services, runtimeOptions);

            await progress(new StartupProgressUpdate(
                selection.IsRealPlc ? 5 : 4,
                "初始化数据库和日志",
                60));
            await host.Services.GetRequiredService<SmartScadaDatabaseInitializer>()
                .InitializeAsync();
            var runtimeLogService = host.Services.GetRequiredService<IAppRuntimeLogService>();
            ScadaLogger.Initialize(runtimeLogService);
            ScadaLogger.Info($"ScadaLogger 初始化完成，运行模式：{runtimeOptions.Mode}", LogModule.Startup);

            await progress(new StartupProgressUpdate(
                selection.IsRealPlc ? 6 : 5,
                "启动历史订阅与 MES 队列",
                70));
            await StartBackgroundServicesAsync(host, cancellationToken);

            if (runtimeOptions.IsRealPlc)
            {
                await progress(new StartupProgressUpdate(7, "启动真实通信运行时", 80));
                var communicationRuntimeService = host.Services.GetRequiredService<ICommunicationRuntimeService>();
                if (!communicationRuntimeService.IsRunning)
                    await communicationRuntimeService.StartAsync();

                await progress(new StartupProgressUpdate(8, "读取通信健康状态", 90));
                await host.Services.GetRequiredService<ICommunicationHealthService>()
                    .GetAllHealthAsync(cancellationToken);
            }

            await progress(new StartupProgressUpdate(
                runtimeOptions.IsRealPlc ? 9 : 6,
                "读取系统状态",
                96));
            await host.Services.GetRequiredService<ISystemRuntimeService>()
                .GetCurrentStateAsync();

            await progress(new StartupProgressUpdate(
                runtimeOptions.IsRealPlc ? 10 : 7,
                "进入主界面",
                100));

            return host;
        }
        catch
        {
            if (host is not null)
            {
                await StopAndDisposeAsync(host);
            }

            throw;
        }
    }

    private static void VerifyRequiredServices(IServiceProvider services, RuntimeOptions runtimeOptions)
    {
        services.GetRequiredService<RuntimeOptions>();
        services.GetRequiredService<IAppRuntimeLogService>();
        services.GetRequiredService<ITagQueryService>();
        services.GetRequiredService<IMesApplicationService>();
        services.GetRequiredService<ISystemRuntimeService>();
        services.GetRequiredService<ICommunicationHealthService>();

        if (runtimeOptions.IsRealPlc)
        {
            services.GetRequiredService<ICommunicationRuntimeService>();
            return;
        }

        services.GetRequiredService<ISimulatorRuntimeLoopService>();
        services.GetRequiredService<ISimulatorConnectionControlService>();
    }

    private static async Task StartBackgroundServicesAsync(IHost host, CancellationToken cancellationToken)
    {
        var tagQueryService = host.Services.GetRequiredService<ITagQueryService>();
        var tagHistorySubscriber = host.Services.GetRequiredService<TagHistorySubscriber>();
        var tagNames = (await tagQueryService.GetAllTagsAsync())
            .Select(x => x.Name)
            .ToArray();

        await tagHistorySubscriber.StartAsync(tagNames);
        host.Services.GetRequiredService<MesUploadWorker>().Start();
    }

    private static async Task StopAndDisposeAsync(IHost host)
    {
        try
        {
            await host.StopAsync();
        }
        finally
        {
            host.Dispose();
        }
    }
}
