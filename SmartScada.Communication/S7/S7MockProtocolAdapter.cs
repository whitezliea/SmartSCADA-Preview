using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.S7;

public sealed class S7MockProtocolAdapter :
    IPollingProtocolAdapter,
    IWritableProtocolAdapter
{
    private readonly Dictionary<string, object?> values = new(StringComparer.OrdinalIgnoreCase);
    private bool isOpen;

    public S7MockProtocolAdapter(string deviceId)
    {
        DeviceId = string.IsNullOrWhiteSpace(deviceId) ? "S7_MOCK_01" : deviceId;
    }

    public string DeviceId { get; }
    public ProtocolKind Protocol => ProtocolKind.SiemensS7;
    public ProtocolCapabilities Capabilities =>
        ProtocolCapabilities.Read |
        ProtocolCapabilities.Write |
        ProtocolCapabilities.BatchRead |
        ProtocolCapabilities.HealthCheck;

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        isOpen = true;
        return Task.CompletedTask;
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        isOpen = false;
        return Task.CompletedTask;
    }

    public Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeviceHealthSnapshot
        {
            DeviceId = DeviceId,
            IsConnected = isOpen,
            Quality = isOpen ? TagQuality.Good : TagQuality.Stale,
            LastError = isOpen ? null : "S7 mock adapter is closed.",
            LastUpdatedAt = DateTime.UtcNow
        });

    public Task<IReadOnlyList<TagReadResult>> ReadAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var results = requests
            .Select(request =>
            {
                if (!S7AddressParser.IsSupported(request.Address))
                {
                    return new TagReadResult(
                        request.TagName,
                        null,
                        TagQuality.Bad,
                        now,
                        $"Unsupported S7 address '{request.Address}'.");
                }

                values.TryGetValue(request.TagName, out var value);
                return new TagReadResult(
                    request.TagName,
                    value ?? CreateDefaultValue(request.DataType),
                    isOpen ? TagQuality.Good : TagQuality.Stale,
                    now,
                    isOpen ? null : "S7 mock adapter is closed.");
            })
            .ToArray();

        return Task.FromResult<IReadOnlyList<TagReadResult>>(results);
    }

    public Task<TagWriteResult> WriteAsync(
        TagWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!S7AddressParser.IsSupported(request.Address))
        {
            return Task.FromResult(new TagWriteResult(
                request.TagName,
                request.Value,
                TagQuality.Bad,
                DateTime.UtcNow,
                $"Unsupported S7 address '{request.Address}'."));
        }

        values[request.TagName] = request.Value;
        return Task.FromResult(new TagWriteResult(
            request.TagName,
            request.Value,
            isOpen ? TagQuality.Good : TagQuality.Stale,
            DateTime.UtcNow,
            isOpen ? null : "S7 mock adapter is closed."));
    }

    public ValueTask DisposeAsync() => new(CloseAsync());

    private static object? CreateDefaultValue(TagDataType dataType) =>
        dataType switch
        {
            TagDataType.Bool => false,
            TagDataType.Int16 => (short)0,
            TagDataType.Int32 => 0,
            TagDataType.Float32 => 0f,
            TagDataType.Float64 => 0d,
            TagDataType.String => string.Empty,
            TagDataType.DateTime => DateTime.MinValue,
            _ => null
        };
}
