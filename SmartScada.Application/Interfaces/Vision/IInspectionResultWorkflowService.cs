using SmartScada.Domain.Common;
using SmartScada.Domain.Vision;

namespace SmartScada.Application.Interfaces.Vision;

public interface IInspectionResultWorkflowService
{
    Task<Result> HandleInspectionResultAsync(
        InspectionResult result,
        CancellationToken cancellationToken = default);
}
