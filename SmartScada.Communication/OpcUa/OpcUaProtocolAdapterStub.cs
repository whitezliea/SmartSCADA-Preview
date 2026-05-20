using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.OpcUa;

public sealed class OpcUaProtocolAdapterStub :
    IPollingProtocolAdapter,
    ISubscriptionProtocolAdapter,
    IWritableProtocolAdapter
{
    public OpcUaProtocolAdapterStub(string deviceId)
    {
        DeviceId = string.IsNullOrWhiteSpace(deviceId) ? "OPCUA_STUB_01" : deviceId;
    }

    public string DeviceId { get; }
    public ProtocolKind Protocol => ProtocolKind.OpcUa;
    public ProtocolCapabilities Capabilities =>
        ProtocolCapabilities.Read |
        ProtocolCapabilities.Write |
        ProtocolCapabilities.Subscribe |
        ProtocolCapabilities.Browse |
        ProtocolCapabilities.HealthCheck;

    public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeviceHealthSnapshot
        {
            DeviceId = DeviceId,
            IsConnected = false,
            Quality = TagQuality.Stale,
            LastError = "OPC UA adapter is a stub and is not connected.",
            LastUpdatedAt = DateTime.UtcNow
        });

    public Task<IReadOnlyList<TagReadResult>> ReadAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TagReadResult>>(requests
            .Select(x => new TagReadResult(
                x.TagName,
                null,
                TagQuality.Stale,
                DateTime.UtcNow,
                "OPC UA read is reserved for a later implementation."))
            .ToArray());

    public Task SubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        ITagSampleSink sink,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task UnsubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<TagWriteResult> WriteAsync(
        TagWriteRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TagWriteResult(
            request.TagName,
            request.Value,
            TagQuality.Stale,
            DateTime.UtcNow,
            "OPC UA write is reserved for a later implementation."));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
