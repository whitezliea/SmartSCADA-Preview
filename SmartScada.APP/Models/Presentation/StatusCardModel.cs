namespace SmartScada.App.Models.Presentation;

public sealed class StatusCardModel
{
    public string Title { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string StatusColor { get; init; } = "Gray";
    public string IconKey { get; init; } = string.Empty;
}
