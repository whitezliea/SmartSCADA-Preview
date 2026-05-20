using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Domain.Alarms;

namespace SmartScada.Infrastructure.Alarms;

public sealed class InMemoryAlarmRuleRepository : IAlarmRuleRepository
{
    private readonly IReadOnlyList<AlarmRule> rules;

    public InMemoryAlarmRuleRepository(IEnumerable<AlarmRule> rules)
    {
        this.rules = rules.ToArray();
    }

    public Task<IReadOnlyList<AlarmRule>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(rules);

    public Task<IReadOnlyList<AlarmRule>> GetByTagAsync(string tagName, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AlarmRule>>(
            rules.Where(x => string.Equals(x.TagName, tagName, StringComparison.OrdinalIgnoreCase)).ToArray());
}
