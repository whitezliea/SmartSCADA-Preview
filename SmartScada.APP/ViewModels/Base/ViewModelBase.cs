using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Logs;

namespace SmartScada.App.ViewModels.Base;

public abstract partial class ViewModelBase : ObservableObject
{
    // ═══════════════════════════════════════════
    // 日志依赖（protected，子类可以直接用）
    // ═══════════════════════════════════════════
    private IAppRuntimeLogService? _log;
    protected IAppRuntimeLogService Log =>
    _log ?? throw new InvalidOperationException(
        "日志服务未注入。请在构造函数中接收 IAppRuntimeLogService 参数。");

    /// <summary>
    /// 子类构造函数必须调用此方法注入日志服务。
    /// </summary>
    protected void InjectLog(IAppRuntimeLogService logService)
    {
        _log = logService;
    }

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? busyMessage;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool hasError;

    public virtual Task InitializeAsync(object? parameter = null)
    {
        return Task.CompletedTask;
    }

    public virtual Task RefreshAsync()
    {
        return Task.CompletedTask;
    }

    public virtual Task CloseAsync()
    {
        return Task.CompletedTask;
    }

    // ═══════════════════════════════════════════
    // RunBusyAsync — 增加日志记录
    // ═══════════════════════════════════════════
    protected async Task RunBusyAsync(
        Func<Task> action,
        string? busyMessage = null,
        Action<Exception>? onError = null)
    {
        if (IsBusy) return;

        var callerName = GetType().Name;
        var operationName = busyMessage ?? "未命名操作";

        try
        {
            IsBusy = true;
            BusyMessage = busyMessage;
            ClearError();

            Log?.LogDebug(LogModule.Command,
                $"[{callerName}] 异步操作开始: {operationName}");

            await action();

            Log?.LogDebug(LogModule.Command,
                $"[{callerName}] 异步操作完成: {operationName}");
        }
        catch (Exception ex)
        {
            SetError(ex.Message);

            Log?.LogError(LogModule.Command,
                $"[{callerName}] 异步操作失败: {operationName}", ex);

            onError?.Invoke(ex);
        }
        finally
        {
            IsBusy = false;
            BusyMessage = null;
        }
    }

    // ═══════════════════════════════════════════
    // SetError — 增加日志记录
    // ═══════════════════════════════════════════
    protected void SetError(string message)
    {
        ErrorMessage = message;
        HasError = true;

        Log?.LogWarning(LogModule.ViewModel,
            $"[{GetType().Name}] 错误状态: {message}");
    }

    protected void ClearError()
    {
        if (HasError)
        {
            Log?.LogDebug(LogModule.ViewModel,
                $"[{GetType().Name}] 错误已清除");
        }
        ErrorMessage = null;
        HasError = false;
    }
}
