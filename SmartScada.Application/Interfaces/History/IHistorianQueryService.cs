namespace SmartScada.Application.Interfaces.History;

public interface IHistorianQueryService
{
    Task<IReadOnlyList<TagHistoryPointDto>> QueryTagHistoryAsync(
        string tagName,
        DateTime from,
        DateTime to,
        int maxPoints = 1000,
        CancellationToken cancellationToken = default);
}
