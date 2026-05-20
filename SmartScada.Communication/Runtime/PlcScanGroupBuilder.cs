using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public static class PlcScanGroupBuilder
{
    public static IReadOnlyList<PlcScanGroupDefinition> BuildDefinitions(PlcTagCatalog catalog)
    {
        return catalog
            .GetAll()
            .GroupBy(x => new
            {
                DeviceId = x.DeviceId.Value,
                x.ScanRateMs,
                Area = x.Address.Area,
                DbNumber = x.Address.DbNumber
            })
            .Select(group => new PlcScanGroupDefinition(
                $"{group.Key.DeviceId}-{group.Key.Area}-{group.Key.ScanRateMs}ms",
                group.First().DeviceId,
                group.Key.ScanRateMs,
                group.OrderBy(x => x.Address).ToArray()))
            .OrderBy(x => x.DeviceId.Value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.ScanRateMs)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
