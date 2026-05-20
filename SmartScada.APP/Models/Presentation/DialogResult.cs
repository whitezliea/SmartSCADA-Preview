namespace SmartScada.App.Models.Presentation;

public sealed class DialogResult<T>
{
    public bool IsConfirmed { get; init; }
    public T? Value { get; init; }
    public bool IsCancelled => !IsConfirmed;

    public static DialogResult<T> Confirm(T value) =>
        new() { IsConfirmed = true, Value = value };

    public static DialogResult<T> Cancel() =>
        new() { IsConfirmed = false };
}
