using Microsoft.Extensions.DependencyInjection;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Logs;

namespace SmartScada.App.Services.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IServiceProvider serviceProvider;
    private readonly NavigationStore navigationStore;
    private readonly IAppRuntimeLogService logService;

    public NavigationService(
        IServiceProvider serviceProvider,
        NavigationStore navigationStore,
        IAppRuntimeLogService logService)
    {
        this.serviceProvider = serviceProvider;
        this.navigationStore = navigationStore;
        this.logService = logService;
    }

    public PageViewModelBase? CurrentPage => navigationStore.CurrentPage;

    public async Task NavigateToAsync<TViewModel>(object? parameter = null)
        where TViewModel : PageViewModelBase
    {
        var viewModelName = typeof(TViewModel).Name;

        logService.LogInfo(LogModule.Navigation,
            $"导航请求: → {viewModelName}");

        try
        {
            // 1. 离开旧页面
            if (navigationStore.CurrentPage is not null)
            {
                var oldName = navigationStore.CurrentPage.GetType().Name;
                logService.LogDebug(LogModule.Navigation,
                    $"离开页面: {oldName}");

                await navigationStore.CurrentPage.OnNavigatedFromAsync();
            }

            // 2. 解析新页面
            logService.LogDebug(LogModule.Navigation,
                $"DI 解析: {viewModelName}");

            var nextPage = serviceProvider.GetRequiredService<TViewModel>();

            // 3. 切换
            navigationStore.CurrentPage = nextPage;

            // 4. 进入新页面
            logService.LogDebug(LogModule.Navigation,
                $"进入页面: {viewModelName}");

            await nextPage.OnNavigatedToAsync(parameter);

            logService.LogInfo(LogModule.Navigation,
                $"导航完成: {viewModelName}", $"参数: {parameter}");
        }
        catch (Exception ex)
        {
            logService.LogError(LogModule.Navigation,
                $"导航失败: → {viewModelName}", ex,
                $"参数: {parameter}, 当前页: {CurrentPage?.GetType().Name}");

            throw;  // 重新抛出，让上层决定如何处理
        }
    }
}
