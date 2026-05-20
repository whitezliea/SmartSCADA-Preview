using System.Collections.ObjectModel;
using System.Windows;
using SmartScada.App.Models.Presentation;

namespace SmartScada.App.Services.Toasts;

public sealed class ToastStore
{
    public ObservableCollection<ToastMessage> Messages { get; } = new();

    public void Add(ToastMessage message)
    {
        RunOnUiThread(() => Messages.Add(message));

        if (message.AutoCloseSeconds > 0)
        {
            _ = Task.Delay(message.AutoCloseSeconds * 1000)
                .ContinueWith(_ => Remove(message.Id), TaskScheduler.Default);
        }
    }

    public void Remove(Guid id)
    {
        RunOnUiThread(() =>
        {
            var msg = Messages.FirstOrDefault(m => m.Id == id);
            if (msg is not null)
                Messages.Remove(msg);
        });
    }

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = global::System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }
}
