using CommunityToolkit.Mvvm.ComponentModel;
using SmartScada.App.ViewModels.Base;
using SmartScada.Domain.Vision;

namespace SmartScada.App.ViewModels.Pages.Vision;

public partial class InspectionResultItemViewModel : SelectableItemViewModelBase
{
    [ObservableProperty]
    private string resultId = string.Empty;

    [ObservableProperty]
    private string recipe = string.Empty;

    [ObservableProperty]
    private string result = string.Empty;

    [ObservableProperty]
    private string defectType = "None";

    [ObservableProperty]
    private double confidence;

    [ObservableProperty]
    private DateTime detectionTime;

    [ObservableProperty]
    private string mesUploadStatus = "Uploaded";

    public InspectionResultItemViewModel(InspectionResult result)
    {
        Id = result.Id;
        ResultId = result.Id;
        Recipe = result.RecipeId;
        Result = result.Status switch
        {
            InspectionStatus.Pass => "OK",
            InspectionStatus.Fail => "NG",
            _ => result.Status.ToString()
        };
        DefectType = result.Defects.FirstOrDefault()?.Description ?? "None";
        Confidence = result.Defects.FirstOrDefault()?.Confidence ?? 0.985;
        DetectionTime = result.InspectedAt.ToLocalTime();
        DisplayName = $"{Result} {DetectionTime:HH:mm:ss}";
    }
}
