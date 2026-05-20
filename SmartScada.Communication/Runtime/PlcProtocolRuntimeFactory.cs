using SmartScada.Communication.Configuration;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Modbus;

namespace SmartScada.Communication.Runtime;

internal static class PlcProtocolRuntimeFactory
{
    public static PlcProtocolRuntime CreateDefault()
    {
        var options = PlcDefaultOptionsFactory.Create();
        IReadOnlyList<IPlcAddressParser> parsers = new IPlcAddressParser[]
        {
            new ModbusAddressParser()
        };

        var catalog = new PlcTagCatalog(options, parsers);
        var cache = new PlcTagCache(catalog.GetAll());
        IReadOnlyList<IPlcDriverFactory> factories = new IPlcDriverFactory[]
        {
            new ModbusTcpPlcDriverFactory()
        };
        var manager = new PlcDriverManager(options, catalog, factories);

        return new PlcProtocolRuntime(catalog, cache, manager);
    }
}

internal sealed class PlcProtocolRuntime
{
    public PlcProtocolRuntime(
        PlcTagCatalog catalog,
        PlcTagCache cache,
        IPlcDriverManager driverManager)
    {
        Catalog = catalog;
        Cache = cache;
        DriverManager = driverManager;
    }

    public PlcTagCatalog Catalog { get; }
    public PlcTagCache Cache { get; }
    public IPlcDriverManager DriverManager { get; }
}
