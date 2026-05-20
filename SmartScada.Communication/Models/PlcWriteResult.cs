using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Models;

public sealed class PlcWriteResult
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public PlcAddress Address { get; }
    public object? WrittenValue { get; }
    public TagQuality Quality { get; }
    public DateTime Timestamp { get; }
    public string? Error { get; }

    private PlcWriteResult(
        bool isSuccess,
        PlcAddress address,
        object? writtenValue,
        TagQuality quality,
        DateTime timestamp,
        string? error)
    {
        IsSuccess = isSuccess;
        Address = address;
        WrittenValue = writtenValue;
        Quality = quality;
        Timestamp = timestamp;
        Error = error;
    }

    public static PlcWriteResult Success(
        PlcAddress address,
        object? writtenValue,
        TagQuality quality = TagQuality.Good,
        DateTime? timestamp = null) =>
        new(true, address, writtenValue, quality, timestamp ?? DateTime.UtcNow, null);

    public static PlcWriteResult Failure(
        PlcAddress address,
        object? attemptedValue,
        string error,
        TagQuality quality = TagQuality.Bad,
        DateTime? timestamp = null) =>
        new(false, address, attemptedValue, quality, timestamp ?? DateTime.UtcNow, error);
}
