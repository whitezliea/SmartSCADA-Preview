namespace SmartScada.App.Models.Navigation;

public sealed class NavigationParameter
{
    public string? TargetId { get; init; }
    public string? Action { get; init; }
    public Dictionary<string, object>? Extras { get; init; }

    public static NavigationParameter WithId(string targetId) =>
        new() { TargetId = targetId };
}
