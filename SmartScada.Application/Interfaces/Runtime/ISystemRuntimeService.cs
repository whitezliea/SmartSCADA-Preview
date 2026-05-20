using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Runtime;

public interface ISystemRuntimeService
{
    Task<SystemState> GetCurrentStateAsync();
    Task<Result> StartProductionAsync();
    Task<Result> StopProductionAsync();
    Task<Result> RestartServiceAsync(string serviceName);
}

public sealed class SystemState
{
    public string LineStatus { get; init; } = "Unknown";
    public string PlcStatus { get; init; } = "Unknown";
    public string VisionStatus { get; init; } = "Unknown";
    public string MesStatus { get; init; } = "Unknown";
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}
