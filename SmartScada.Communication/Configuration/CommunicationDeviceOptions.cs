using SmartScada.Communication.Abstractions;

namespace SmartScada.Communication.Configuration;

public sealed class CommunicationDeviceOptions
{
    public string DeviceId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public ProtocolKind Protocol { get; init; } = ProtocolKind.Unknown;
    public bool Enabled { get; init; } = true;
    public string? Host { get; init; }
    public int? Port { get; init; }
    public int TimeoutMs { get; init; } = 3000;
    public int RetryCount { get; init; } = 3;
    public bool AutoReconnect { get; init; } = true;
    public Dictionary<string, string> Parameters { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
