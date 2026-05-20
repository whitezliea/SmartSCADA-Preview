using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Mes;

namespace SmartScada.App.ViewModels.Pages.Mes;

public partial class MesApiCallLogViewModel : ViewModelBase
{
    [ObservableProperty]
    private DateTime time;

    [ObservableProperty]
    private string method = string.Empty;

    [ObservableProperty]
    private string endpoint = string.Empty;

    [ObservableProperty]
    private int statusCode;

    [ObservableProperty]
    private int durationMs;

    [ObservableProperty]
    private string message = string.Empty;

    public MesApiCallLogViewModel(MesApiCallLog log)
    {
        Time = log.Time.ToLocalTime();
        Method = log.Method;
        Endpoint = log.Endpoint;
        StatusCode = log.StatusCode;
        DurationMs = log.DurationMs;
        Message = log.Message;
    }
}
