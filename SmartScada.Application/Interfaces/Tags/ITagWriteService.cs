using SmartScada.Domain.Common;

namespace SmartScada.Application.Interfaces.Tags;

public interface ITagWriteService
{
    Task<Result> WriteTagValueAsync(string tagName, object value);
    Task<Result> WriteMultipleTagsAsync(Dictionary<string, object> tagValues);
}
