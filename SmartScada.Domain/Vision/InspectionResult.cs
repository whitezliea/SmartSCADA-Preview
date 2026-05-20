namespace SmartScada.Domain.Vision;

public sealed class InspectionResult
{
    public string Id { get; }
    public string RecipeId { get; }
    public InspectionStatus Status { get; }
    public DateTime InspectedAt { get; }
    public IReadOnlyList<DefectInfo> Defects { get; }
    public double CycleTimeMs { get; }

    public InspectionResult(
        string id,
        string recipeId,
        InspectionStatus status,
        DateTime inspectedAt,
        IReadOnlyList<DefectInfo> defects,
        double cycleTimeMs)
    {
        Id = id;
        RecipeId = recipeId;
        Status = status;
        InspectedAt = inspectedAt;
        Defects = defects;
        CycleTimeMs = cycleTimeMs;
    }
}
