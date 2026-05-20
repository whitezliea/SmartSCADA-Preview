using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Mqtt;

public sealed class MqttProtocolAdapter :
    ISubscriptionProtocolAdapter,
    IWritableProtocolAdapter
{
    private readonly MqttPayloadParser payloadParser = new();
    private MqttTopicMapper topicMapper = new(Array.Empty<TagReadRequest>());
    private ITagSampleSink? sink;
    private bool isOpen;

    public MqttProtocolAdapter(string deviceId)
    {
        DeviceId = string.IsNullOrWhiteSpace(deviceId) ? "MQTT_EDGE_01" : deviceId;
    }

    public string DeviceId { get; }
    public ProtocolKind Protocol => ProtocolKind.Mqtt;
    public ProtocolCapabilities Capabilities =>
        ProtocolCapabilities.Subscribe |
        ProtocolCapabilities.Publish |
        ProtocolCapabilities.Write |
        ProtocolCapabilities.HealthCheck;

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        isOpen = true;
        return Task.CompletedTask;
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        isOpen = false;
        sink = null;
        return Task.CompletedTask;
    }

    public Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DeviceHealthSnapshot
        {
            DeviceId = DeviceId,
            IsConnected = isOpen,
            Quality = isOpen ? TagQuality.Good : TagQuality.Stale,
            LastError = isOpen ? null : "MQTT adapter is closed.",
            LastUpdatedAt = DateTime.UtcNow
        });

    public Task SubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        ITagSampleSink sink,
        CancellationToken cancellationToken = default)
    {
        topicMapper = new MqttTopicMapper(requests);
        this.sink = sink;
        return Task.CompletedTask;
    }

    public Task UnsubscribeAsync(
        IReadOnlyList<TagReadRequest> requests,
        CancellationToken cancellationToken = default)
    {
        topicMapper = new MqttTopicMapper(Array.Empty<TagReadRequest>());
        sink = null;
        return Task.CompletedTask;
    }

    public async Task PublishReceivedMessageAsync(
        string topic,
        string payload,
        CancellationToken cancellationToken = default)
    {
        if (sink is null || !topicMapper.TryGetTagByTopic(topic, out var tag))
            return;

        var sample = payloadParser.Parse(tag, payload, DeviceId);
        await sink.PublishAsync(sample, cancellationToken);
    }

    public Task<TagWriteResult> WriteAsync(
        TagWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        var topic = MqttTopicMapper.GetCommandTopic(request.TagName);
        return Task.FromResult(new TagWriteResult(
            request.TagName,
            request.Value,
            isOpen ? TagQuality.Good : TagQuality.Stale,
            DateTime.UtcNow,
            isOpen ? null : $"MQTT command topic '{topic}' was not published because adapter is closed."));
    }

    public ValueTask DisposeAsync() => new(CloseAsync());
}
