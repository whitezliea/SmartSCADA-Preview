namespace SmartScada.Communication.Abstractions;

[Flags]
public enum ProtocolCapabilities
{
    None = 0,
    Read = 1,
    Write = 2,
    BatchRead = 4,
    Subscribe = 8,
    Publish = 16,
    Browse = 32,
    Command = 64,
    HealthCheck = 128
}
