namespace SmartScada.Infrastructure.Storage.Historian;

public sealed class TagArchivePolicy
{
    public string TagName { get; init; } = "*";
    public int PeriodicArchiveMs { get; init; } = 5000;
    public double Deadband { get; init; }
    public bool ArchiveOnQualityChanged { get; init; } = true;
    public bool ArchiveOnAlarm { get; init; } = true;

    public TagArchivePolicy WithTagName(string tagName) =>
        new()
        {
            TagName = tagName,
            PeriodicArchiveMs = PeriodicArchiveMs,
            Deadband = Deadband,
            ArchiveOnQualityChanged = ArchiveOnQualityChanged,
            ArchiveOnAlarm = ArchiveOnAlarm
        };
}
