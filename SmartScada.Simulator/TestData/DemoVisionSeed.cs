using SmartScada.Domain.Vision;

namespace SmartScada.Simulator.TestData;

public static class DemoVisionSeed
{
    public const string DefaultRecipeId = "Recipe-A";

    public static IReadOnlyList<Recipe> CreateRecipes() =>
        new[]
        {
            new Recipe("Recipe-A", "Recipe-A", "Product-A"),
            new Recipe("Recipe-B", "Recipe-B", "Product-B")
        };

    public static IReadOnlyList<InspectionResult> CreateInitialResults()
    {
        return new[]
        {
            new InspectionResult(
                "SIM-VISION-001",
                "Recipe-A",
                InspectionStatus.Pass,
                DateTime.UtcNow.AddSeconds(-8),
                Array.Empty<DefectInfo>(),
                3200),
            new InspectionResult(
                "SIM-VISION-002",
                "Recipe-A",
                InspectionStatus.Fail,
                DateTime.UtcNow.AddSeconds(-28),
                new[] { new DefectInfo("Scratch", "Scratch", "X:42,Y:16", 0.871) },
                3300),
            new InspectionResult(
                "SIM-VISION-003",
                "Recipe-A",
                InspectionStatus.Pass,
                DateTime.UtcNow.AddSeconds(-45),
                Array.Empty<DefectInfo>(),
                3100)
        };
    }
}
