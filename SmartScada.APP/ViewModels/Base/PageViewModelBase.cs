namespace SmartScada.App.ViewModels.Base;

public abstract partial class PageViewModelBase : ViewModelBase
{
    public abstract string PageKey { get; }

    public virtual bool KeepAlive => true;

    public bool IsLoaded { get; private set; }

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        if (!IsLoaded)
        {
            await InitializeAsync(parameter);
            IsLoaded = true;
        }
        else
        {
            await RefreshAsync();
        }
    }

    public virtual Task OnNavigatedFromAsync()
    {
        return Task.CompletedTask;
    }
}
