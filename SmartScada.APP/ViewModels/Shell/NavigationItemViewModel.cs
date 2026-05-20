using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Shell;

public sealed class NavigationItemViewModel : SelectableItemViewModelBase
{
    public string Key { get; }
    public string IconKey { get; }

    public NavigationItemViewModel(string key, string displayName, string iconKey)
    {
        Key = key;
        Id = key;
        DisplayName = displayName;
        IconKey = iconKey;
    }
}
