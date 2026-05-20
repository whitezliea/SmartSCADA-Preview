namespace SmartScada.Domain.Vision;

public sealed class DefectInfo
{
    public string DefectCode { get; }
    public string Description { get; }
    public string? Location { get; }
    public double Confidence { get; }

    public DefectInfo(string defectCode, string description, string? location, double confidence)
    {
        DefectCode = defectCode;
        Description = description;
        Location = location;
        Confidence = confidence;
    }
}
