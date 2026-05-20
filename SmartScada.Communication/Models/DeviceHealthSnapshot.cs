using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed class DeviceHealthSnapshot
{
    public string DeviceId { get; init; } = string.Empty;
    public bool IsConnected { get; init; }
    public TagQuality Quality { get; init; } = TagQuality.Stale;
    public string? LastError { get; init; }
    public DateTime LastUpdatedAt { get; init; } = DateTime.UtcNow;
}
