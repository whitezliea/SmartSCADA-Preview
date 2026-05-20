using SmartScada.Domain.Tags;

namespace SmartScada.Infrastructure.Storage.Historian;

public interface IHistorianWriter
{
    Task WriteTagAsync(
        string tagName,
        object? value,
        TagQuality quality,
        DateTime timestamp,
        string archiveReason,
        CancellationToken cancellationToken = default);
}
