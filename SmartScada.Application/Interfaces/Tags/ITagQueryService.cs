using SmartScada.Domain.Tags;

namespace SmartScada.Application.Interfaces.Tags;

public interface ITagQueryService
{
    Task<IReadOnlyList<Tag>> GetAllTagsAsync();
    Task<Tag?> GetTagAsync(TagId tagId);
    Task<IReadOnlyList<Tag>> GetTagsBySourceAsync(TagSource source);
}
