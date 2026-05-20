namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class HistorianOptions
{
    public bool Enabled { get; init; } = true;
    public int QueueCapacity { get; init; } = 4096;
    public TagArchivePolicy DefaultPolicy { get; init; } = new() { TagName = "*" };
    public List<TagArchivePolicy> Policies { get; init; } = new();

    public IReadOnlyList<TagArchivePolicy> BuildPolicies()
    {
        var policies = new List<TagArchivePolicy>();
        policies.Add(DefaultPolicy.WithTagName("*"));
        policies.AddRange(Policies);
        return policies;
    }
}
