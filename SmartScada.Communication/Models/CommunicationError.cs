namespace SmartScada.Communication.Models;

public sealed record CommunicationError(
    string DeviceId,
    string Message,
    DateTime Timestamp,
    Exception? Exception = null);
