using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Serial;

public sealed class SerialProtocolAdapterStub :
    ISubscriptionProtocolAdapter,
    IWritableProtocolAdapter
{
    public SerialProtocolAdapterStub(string deviceId)
    {
        DeviceId = string.IsNullOrWhiteSpace(deviceId) ? "SERIAL_STUB_01" : deviceId;
    }

    public string DeviceId { get; }
    public ProtocolKind Protocol => ProtocolKind.Serial;
    public ProtocolCapabilities Capabilities =>
        ProtocolCapabilities.Subscribe |
        ProtocolCapabilities.Write |
        ProtocolCapabilities.HealthCheck;

    public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeviceHealthSnapshot
        {
            DeviceId = DeviceId,
            IsConnected = false,
            Quality = TagQuality.Stale,
            LastError = "Serial adapter is a stub and is not connected.",
            LastUpdatedAt = DateTime.UtcNow
        });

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
            "Serial write is reserved for a later implementation."));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
