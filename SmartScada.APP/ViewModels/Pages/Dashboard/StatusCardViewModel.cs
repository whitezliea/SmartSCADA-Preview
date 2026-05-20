using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.Dashboard;

public partial class StatusCardViewModel : ViewModelBase
{
    [ObservableProperty]
    private string cardTitle = string.Empty;

    [ObservableProperty]
    private string cardValue = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private string statusColor = "Gray";

    public StatusCardViewModel(string title, string value, string status, string color)
    {
        CardTitle = title;
        CardValue = value;
        Status = status;
        StatusColor = color;
    }
}
