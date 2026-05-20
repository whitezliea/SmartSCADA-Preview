using SmartScada.Domain.Tags;

namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class ArchivePolicyEvaluator
{
    private readonly Dictionary<string, object?> lastValues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TagQuality> lastQualities = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> lastArchivedAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TagArchivePolicy> policies;
    private readonly TagArchivePolicy defaultPolicy;
    private readonly object syncRoot = new();

    public ArchivePolicyEvaluator(IEnumerable<TagArchivePolicy>? policies = null)
    {
        var configuredPolicies = policies?.ToArray() ?? Array.Empty<TagArchivePolicy>();
        this.policies = configuredPolicies
            .Where(x => !string.IsNullOrWhiteSpace(x.TagName) && x.TagName != "*")
            .ToDictionary(x => x.TagName, x => x, StringComparer.OrdinalIgnoreCase);

        defaultPolicy = configuredPolicies.FirstOrDefault(x => x.TagName == "*") ?? new TagArchivePolicy();
    }

    public bool ShouldArchive(Tag tag, out string archiveReason)
    {
        lock (syncRoot)
        {
            if (!lastValues.TryGetValue(tag.Name, out var lastValue))
            {
                Remember(tag);
                archiveReason = "Initial";
                return true;
            }

            var policy = ResolvePolicy(tag.Name);

            if (policy.ArchiveOnQualityChanged &&
                (!lastQualities.TryGetValue(tag.Name, out var lastQuality) || lastQuality != tag.Quality))
            {
                Remember(tag);
                archiveReason = "QualityChanged";
                return true;
            }

            if (IsOutsideDeadband(lastValue, tag.CurrentValue.Value, policy.Deadband))
            {
                Remember(tag);
                archiveReason = policy.Deadband > 0 ? "DeadbandExceeded" : "ValueChanged";
                return true;
            }

            if (ShouldPeriodicArchive(tag, policy))
            {
                Remember(tag);
                archiveReason = "Periodic";
                return true;
            }

            archiveReason = "None";
            return false;
        }
    }

    private void Remember(Tag tag)
    {
        lastValues[tag.Name] = tag.CurrentValue.Value;
        lastQualities[tag.Name] = tag.Quality;
        lastArchivedAt[tag.Name] = tag.CurrentValue.Timestamp;
    }

    private TagArchivePolicy ResolvePolicy(string tagName) =>
        policies.TryGetValue(tagName, out var policy) ? policy : defaultPolicy;

    private bool ShouldPeriodicArchive(Tag tag, TagArchivePolicy policy)
    {
        if (policy.PeriodicArchiveMs <= 0)
            return false;

        return !lastArchivedAt.TryGetValue(tag.Name, out var lastTimestamp) ||
               tag.CurrentValue.Timestamp - lastTimestamp >= TimeSpan.FromMilliseconds(policy.PeriodicArchiveMs);
    }

    private static bool IsOutsideDeadband(object? lastValue, object? currentValue, double deadband)
    {
        if (Equals(lastValue, currentValue))
            return false;

        if (TryToDouble(lastValue, out var lastNumber) &&
            TryToDouble(currentValue, out var currentNumber))
        {
            return Math.Abs(currentNumber - lastNumber) > deadband;
        }

        return true;
    }

    private static bool TryToDouble(object? value, out double number)
    {
        if (value is null)
        {
            number = 0;
            return false;
        }

        if (value is bool boolean)
        {
            number = boolean ? 1 : 0;
            return true;
        }

        return double.TryParse(Convert.ToString(value), out number);
    }
}
