using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.Services.Navigation;

public interface INavigationService
{
    PageViewModelBase? CurrentPage { get; }

    Task NavigateToAsync<TViewModel>(object? parameter = null)
        where TViewModel : PageViewModelBase;
}
