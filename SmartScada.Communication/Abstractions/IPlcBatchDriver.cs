using SmartScada.Communication.Models;

namespace SmartScada.Communication.Abstractions;

public interface IPlcBatchDriver : IPlcDriver
{
    int MaxBatchSize { get; }

    Task<IReadOnlyList<PlcReadResult>> ReadBatchAsync(
        IReadOnlyList<PlcAddress> addresses,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlcWriteResult>> WriteBatchAsync(
        IReadOnlyDictionary<PlcAddress, object?> values,
        CancellationToken cancellationToken = default);
}
