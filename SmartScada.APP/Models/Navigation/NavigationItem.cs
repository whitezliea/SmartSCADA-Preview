using SmartScada.App.Models.Enums;

namespace SmartScada.App.Models.Navigation;

public sealed class NavigationItem
{
    public string Key { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string IconKey { get; init; } = string.Empty;
    public PageKey PageKey { get; init; }
    public bool IsEnabled { get; init; } = true;
}
