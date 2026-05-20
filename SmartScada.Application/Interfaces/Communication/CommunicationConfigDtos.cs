namespace SmartScada.Application.Interfaces.Communication;

public sealed record CommunicationDeviceConfigDto(
    string DeviceId,
    string Name,
    string Protocol,
    bool Enabled,
    string? Host,
    int? Port,
    int TimeoutMs,
    int RetryCount,
    bool AutoReconnect,
    IReadOnlyDictionary<string, string> Parameters);

public sealed record CommunicationTagConfigDto(
    string Name,
    string DeviceId,
    string Address,
    string? Topic,
    string? PayloadPath,
    string DataType,
    int ScanRateMs,
    bool IsWritable);

public sealed record CommunicationConfigSnapshotDto(
    IReadOnlyList<CommunicationDeviceConfigDto> Devices,
    IReadOnlyList<CommunicationTagConfigDto> Tags);
