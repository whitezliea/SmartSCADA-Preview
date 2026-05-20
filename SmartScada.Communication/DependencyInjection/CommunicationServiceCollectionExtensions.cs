using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.Diagnostics;
using SmartScada.Communication.Models;
using SmartScada.Communication.Modbus;
using SmartScada.Communication.Pipeline;
using SmartScada.Communication.Runtime;

namespace SmartScada.Communication.DependencyInjection;

public static class CommunicationServiceCollectionExtensions
{
    public static IServiceCollection AddCommunication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var communicationOptions = configuration
            .GetSection(CommunicationOptions.SectionName)
            .Get<CommunicationOptions>() ?? new CommunicationOptions();
        return services.AddCommunication(communicationOptions);
    }

    public static IServiceCollection AddCommunication(
        this IServiceCollection services,
        CommunicationOptions communicationOptions)
    {
        var plcOptions = ToPlcOptions(communicationOptions);
        if (plcOptions.Devices.Count == 0 || plcOptions.Tags.Count == 0)
            plcOptions = PlcDefaultOptionsFactory.Create();

        services.AddSingleton(plcOptions);
        services.AddSingleton(communicationOptions);

        services.AddSingleton<IPlcAddressParser, ModbusAddressParser>();
        services.AddSingleton<IPlcDriverFactory, ModbusTcpPlcDriverFactory>();

        services.AddSingleton(sp => new PlcTagCatalog(
            sp.GetRequiredService<PlcOptions>(),
            sp.GetServices<IPlcAddressParser>().ToArray()));

        services.AddSingleton(sp => new PlcTagCache(
            sp.GetRequiredService<PlcTagCatalog>().GetAll()));

        services.AddSingleton<IPlcDriverManager>(sp => new PlcDriverManager(
            sp.GetRequiredService<PlcOptions>(),
            sp.GetRequiredService<PlcTagCatalog>(),
            sp.GetServices<IPlcDriverFactory>().ToArray()));

        services.AddSingleton<PlcCommunicationMetrics>();
        services.AddSingleton<ICommunicationHealthService, PlcCommunicationHealthService>();
        services.AddSingleton<ICommunicationDeviceTestService, CommunicationDeviceTestService>();
        services.AddSingleton<PlcConnectionSupervisor>();
        services.AddSingleton(sp => PlcScanGroupBuilder.BuildDefinitions(sp.GetRequiredService<PlcTagCatalog>()));
        services.AddSingleton(sp =>
            sp.GetRequiredService<IReadOnlyList<PlcScanGroupDefinition>>()
                .Select(x => new PlcScanGroup(
                    x,
                    sp.GetRequiredService<IPlcDriverManager>(),
                    sp.GetRequiredService<PlcTagCache>(),
                    sp.GetRequiredService<PlcCommunicationMetrics>(),
                    sp.GetRequiredService<PlcConnectionSupervisor>(),
                    sp.GetService<ICommunicationAlarmService>()))
                .ToArray());
        services.AddSingleton(sp => new PlcScanScheduler(sp.GetRequiredService<PlcScanGroup[]>()));
        services.AddSingleton<PlcValueChangeDispatcher>();
        services.AddSingleton<ITagSampleProcessor, ScaleOffsetProcessor>();
        services.AddSingleton<ITagSampleProcessor, QualityNormalizeProcessor>();
        services.AddSingleton<TagIngestionPipeline>();
        services.AddSingleton<ITagSampleSink>(sp => sp.GetRequiredService<TagIngestionPipeline>());

        services.AddSingleton<PlcProtocolService>();
        services.AddSingleton<ITagQueryService>(sp => sp.GetRequiredService<PlcProtocolService>());
        services.AddSingleton<ITagWriteService>(sp => sp.GetRequiredService<PlcProtocolService>());
        services.AddSingleton<ITagSubscriptionService>(sp => sp.GetRequiredService<PlcProtocolService>());
        services.AddSingleton<IDeviceQueryService>(sp => sp.GetRequiredService<PlcProtocolService>());
        services.AddSingleton<IDeviceCommandService>(sp => sp.GetRequiredService<PlcProtocolService>());
        services.AddSingleton<ICommunicationRuntimeService, PlcCommunicationRuntimeService>();

        return services;
    }

    private static PlcOptions ToPlcOptions(CommunicationOptions communicationOptions)
    {
        return new PlcOptions
        {
            Devices = communicationOptions.Devices
                .Select(device => new PlcDeviceOptions
                {
                    DeviceId = device.DeviceId,
                    Name = device.Name,
                    Protocol = device.Protocol.ToString(),
                    Host = device.Host ?? "127.0.0.1",
                    Port = device.Port ?? 0,
                    TimeoutMs = device.TimeoutMs,
                    Enabled = device.Enabled,
                    SlaveId = ReadIntParameter(device, "SlaveId", "UnitId")
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
                .ToList(),
            Tags = communicationOptions.Tags
                .Select(tag => new PlcTagOptions
                {
                    Name = tag.Name,
                    DeviceId = tag.DeviceId,
                    Address = tag.Address,
                    DataType = tag.DataType,
                    ScanRateMs = tag.ScanRateMs,
                    IsWritable = tag.IsWritable,
                    Scale = tag.Scale,
                    Offset = tag.Offset
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                .ToList()
        };
    }

    private static int ReadIntParameter(
        CommunicationDeviceOptions device,
        params string[] keys)
    {
        foreach (var key in keys)
        {
            if (device.Parameters.TryGetValue(key, out var value) &&
                int.TryParse(value, out var parsed))
            {
                return parsed;
            }
        }

        return 1;
    }
}
