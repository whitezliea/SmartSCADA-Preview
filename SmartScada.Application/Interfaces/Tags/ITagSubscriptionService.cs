using SmartScada.Domain.Tags;

namespace SmartScada.Application.Interfaces.Tags;

public interface ITagSubscriptionService
{
    Task SubscribeAsync(IReadOnlyList<string> tagNames, Action<Tag> onValueChanged);
    Task UnsubscribeAsync(IReadOnlyList<string> tagNames);
    Task UnsubscribeAllAsync();
}
