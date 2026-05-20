using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed class PlcReadResult
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public PlcAddress Address { get; }
    public object? Value { get; }
    public TagQuality Quality { get; }
    public DateTime Timestamp { get; }
    public string? Error { get; }

    private PlcReadResult(
        bool isSuccess,
        PlcAddress address,
        object? value,
        TagQuality quality,
        DateTime timestamp,
        string? error)
    {
        IsSuccess = isSuccess;
        Address = address;
        Value = value;
        Quality = quality;
        Timestamp = timestamp;
        Error = error;
    }

    public static PlcReadResult Success(
        PlcAddress address,
        object? value,
        TagQuality quality = TagQuality.Good,
        DateTime? timestamp = null) =>
        new(true, address, value, quality, timestamp ?? DateTime.UtcNow, null);

    public static PlcReadResult Failure(
        PlcAddress address,
        string error,
        TagQuality quality = TagQuality.Bad,
        DateTime? timestamp = null) =>
        new(false, address, null, quality, timestamp ?? DateTime.UtcNow, error);
}
