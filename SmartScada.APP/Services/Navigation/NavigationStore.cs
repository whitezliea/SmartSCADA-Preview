using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Logs;

namespace SmartScada.App.Services.Navigation;

public sealed class NavigationStore
{
    private PageViewModelBase? currentPage;
    private readonly IAppRuntimeLogService logService;

    public NavigationStore(IAppRuntimeLogService logService)
    {
        this.logService = logService;
    }
    public PageViewModelBase? CurrentPage
    {
        get => currentPage;
        set
        {
            if (ReferenceEquals(currentPage, value)) return;

            var oldName = currentPage?.GetType().Name ?? "null";
            var newName = value?.GetType().Name ?? "null";

            currentPage = value;

            logService.LogInfo(LogModule.Navigation,
                $"CurrentPage 变更: {oldName} → {newName}");

            CurrentPageChanged?.Invoke();
        }
    }

    public event Action? CurrentPageChanged;
}
