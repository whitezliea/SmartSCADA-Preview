using SmartScada.App.Models.Enums;

namespace SmartScada.App.Models.Presentation;

public sealed class ToastMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Message { get; init; } = string.Empty;
    public ToastLevel Level { get; init; } = ToastLevel.Info;
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public int AutoCloseSeconds { get; init; } = 3;
    public string LevelText => Level.ToString();
}
