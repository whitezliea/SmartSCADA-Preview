using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface ICommunicationAdapter : IAsyncDisposable
{
    string DeviceId { get; }
    ProtocolKind Protocol { get; }
    ProtocolCapabilities Capabilities { get; }

    Task OpenAsync(CancellationToken cancellationToken = default);
    Task CloseAsync(CancellationToken cancellationToken = default);
    Task<DeviceHealthSnapshot> GetHealthAsync(CancellationToken cancellationToken = default);
}
