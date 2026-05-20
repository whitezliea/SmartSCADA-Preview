namespace SmartScada.Communication.Configuration;

public sealed class MqttTopicOptions
{
    public string TagName { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string? CommandTopic { get; init; }
    public string? PayloadPath { get; init; }
}
