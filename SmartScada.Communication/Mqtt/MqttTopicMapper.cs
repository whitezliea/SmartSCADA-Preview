using SmartScada.Communication.Models;

namespace SmartScada.Communication.Mqtt;

public sealed class MqttTopicMapper
{
    private readonly Dictionary<string, TagReadRequest> tagsByTopic;

    public MqttTopicMapper(IEnumerable<TagReadRequest> tags)
    {
        tagsByTopic = tags
            .Where(x => !string.IsNullOrWhiteSpace(x.Address))
            .ToDictionary(x => x.Address, x => x, StringComparer.OrdinalIgnoreCase);
    }

    public bool TryGetTagByTopic(string topic, out TagReadRequest tag) =>
        tagsByTopic.TryGetValue(topic, out tag!);

    public static string GetCommandTopic(string tagName) =>
        $"smartscada/commands/{tagName.Replace('.', '/')}";
}
