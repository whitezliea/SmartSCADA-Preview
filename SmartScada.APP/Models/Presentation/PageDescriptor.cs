namespace SmartScada.App.Models.Presentation;

public sealed class PageDescriptor
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public Type ViewModelType { get; init; } = null!;
    public Type ViewType { get; init; } = null!;
}
