namespace SmartScada.App.Services.UiThread;

public sealed class DispatcherService : IDispatcherService
{
    public void Invoke(Action action)
    {
        if (System.Windows.Application.Current.Dispatcher.CheckAccess())
            action();
        else
            System.Windows.Application.Current.Dispatcher.Invoke(action);
    }

    public Task InvokeAsync(Action action)
    {
        if (System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return System.Windows.Application.Current.Dispatcher.InvokeAsync(action).Task;
    }

    public Task<T> InvokeAsync<T>(Func<T> func)
    {
        if (System.Windows.Application.Current.Dispatcher.CheckAccess())
            return Task.FromResult(func());

        return System.Windows.Application.Current.Dispatcher.InvokeAsync(func).Task;
    }
}
