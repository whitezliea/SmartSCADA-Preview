using SmartScada.App.Bootstrapper;
using System.Windows;

namespace SmartScada.App;

public partial class App : System.Windows.Application
{
    private AppStartup? startup;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            startup = new AppStartup();

            startup.Run();

            TaskScheduler.UnobservedTaskException += App_OnTaskSchedulerUnobservedTaskException;
            AppDomain.CurrentDomain.UnhandledException += App_OnUnhandledException;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }

    private void App_OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            Console.WriteLine(ex);
        }
        else
        {
            Console.WriteLine(e.ExceptionObject);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        TaskScheduler.UnobservedTaskException -= App_OnTaskSchedulerUnobservedTaskException;
        try
        {
            startup?.StopAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
        finally
        {
            startup = null;
        }
    }

    // 全局未处理异常捕获
    private void App_OnDispatcherUnhandledException(object sender,
        System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        Console.WriteLine(e.Exception);
        // 不要设置 e.Handled = true，让应用崩溃是更安全的选择
        // （避免在未知状态下继续运行）
    }

    private void App_OnTaskSchedulerUnobservedTaskException(object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        Console.WriteLine(e.Exception);
        e.SetObserved(); // 防止进程崩溃
    }
}
