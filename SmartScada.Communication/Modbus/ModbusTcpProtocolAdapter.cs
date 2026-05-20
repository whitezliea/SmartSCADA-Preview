using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Modbus;

public sealed class ModbusTcpProtocolAdapter :
    IPollingProtocolAdapter,
    IWritableProtocolAdapter
{
    private readonly IPlcDriver driver;

    public ModbusTcpProtocolAdapter(IPlcDriver driver)
    {
        this.driver = driver;
    }

    public string DeviceId => driver.DeviceId.Value;
    public ProtocolKind Protocol => ProtocolKind.ModbusTcp;
    public ProtocolCapabilities Capabilities =>
        ProtocolCapabilities.Read |
        ProtocolCapabilities.Write |
        ProtocolCapabilities.BatchRead |
        ProtocolCapabilities.HealthCheck;

    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        var result = await driver.ConnectAsync(cancellationToken);
        if (result.IsFailure)
            throw new InvalidOperationException(result.Error);
    }

    public Task CloseAsync(CancellationToken cancellationToken = default) =>
        driver.DisconnectAsync(cancellationToken);

    public Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeviceHealthSnapshot
        {
            DeviceId = DeviceId,
            IsConnected = driver.IsConnected,
            Quality = driver.IsConnected ? TagQuality.Good : TagQuality.Stale,
            LastError = driver.IsConnected ? null : "Modbus TCP driver is disconnected.",
            LastUpdatedAt = DateTime.UtcNow
        });

    public async Task<IReadOnlyList<TagReadResult>> ReadAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default)
    {
        var results = new List<TagReadResult>(requests.Count);

        foreach (var request in requests)
        {
            if (!TryCreateAddress(request.DeviceId, request.Address, request.DataType, out var address, out var error))
            {
                results.Add(new TagReadResult(
                    request.TagName,
                    null,
                    TagQuality.Bad,
                    DateTime.UtcNow,
                    error));
                continue;
            }

            var result = await driver.ReadAsync(address, cancellationToken);
            results.Add(new TagReadResult(
                request.TagName,
                result.Value,
                result.Quality,
                result.Timestamp,
                result.Error));
        }

        return results;
    }

    public async Task<TagWriteResult> WriteAsync(
        TagWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TryCreateAddress(request.DeviceId, request.Address, request.DataType, out var address, out var error))
        {
            return new TagWriteResult(
                request.TagName,
                request.Value,
                TagQuality.Bad,
                DateTime.UtcNow,
                error);
        }

        var result = await driver.WriteAsync(address, request.Value, cancellationToken);
        return new TagWriteResult(
            request.TagName,
            result.WrittenValue,
            result.Quality,
            result.Timestamp,
            result.Error);
    }

    public ValueTask DisposeAsync()
    {
        return new ValueTask(CloseAsync());
    }

    private static bool TryCreateAddress(
        string deviceId,
        string addressText,
        TagDataType dataType,
        out PlcAddress address,
        out string? error)
    {
        address = default!;
        error = null;

        try
        {
            var parser = new ModbusAddressParser();
            var result = parser.Parse(
                new DeviceId(string.IsNullOrWhiteSpace(deviceId) ? "ADAPTER" : deviceId),
                "ModbusTcp",
                addressText,
                dataType);

            if (result.IsFailure || result.Value is null)
            {
                error = result.Error ?? $"Invalid Modbus address '{addressText}'.";
                return false;
            }

            address = result.Value;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
