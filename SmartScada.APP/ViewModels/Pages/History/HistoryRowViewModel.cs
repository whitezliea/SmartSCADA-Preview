using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;

namespace SmartScada.App.ViewModels.Pages.History;

public partial class HistoryRowViewModel : ViewModelBase
{
    [ObservableProperty]
    private DateTime time;

    [ObservableProperty]
    private double value;

    [ObservableProperty]
    private string valueText = string.Empty;

    [ObservableProperty]
    private bool isNumeric = true;

    [ObservableProperty]
    private string quality = "Good";

    [ObservableProperty]
    private string archiveReason = string.Empty;
}
