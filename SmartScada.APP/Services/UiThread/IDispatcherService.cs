namespace SmartScada.App.Services.UiThread;

public interface IDispatcherService
{
    void Invoke(Action action);
    Task InvokeAsync(Action action);
    Task<T> InvokeAsync<T>(Func<T> func);
}
