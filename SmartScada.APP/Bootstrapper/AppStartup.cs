using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartScada.App.ViewModels.Shell;
using SmartScada.App.ViewModels.Startup;
using SmartScada.App.Views.Shell;
using SmartScada.App.Views.Startup;

namespace SmartScada.App.Bootstrapper;

public sealed class AppStartup
{
    private IHost? runtimeHost;

    public void Run()
    {
        var startupView = new StartupView();
        var startupViewModel = new StartupViewModel(
            new RuntimeHostFactory(),
            ShowMainShell,
            () => global::System.Windows.Application.Current.Shutdown());

        startupViewModel.RequestClose += startupView.Close;
        startupView.DataContext = startupViewModel;

        global::System.Windows.Application.Current.MainWindow = startupView;
        startupView.Show();
    }

    private void ShowMainShell(IHost host)
    {
        runtimeHost = host;

        var mainShell = new MainShellView
        {
            DataContext = runtimeHost.Services.GetRequiredService<MainShellViewModel>()
        };

        global::System.Windows.Application.Current.MainWindow = mainShell;
        mainShell.Show();
    }

    public async Task StopAsync()
    {
        if (runtimeHost is null)
            return;

        try
        {
            await runtimeHost.StopAsync();
        }
        finally
        {
            runtimeHost.Dispose();
            runtimeHost = null;
        }
    }
}
