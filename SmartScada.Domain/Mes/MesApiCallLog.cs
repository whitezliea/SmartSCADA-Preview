namespace SmartScada.Domain.Mes;

public sealed class MesApiCallLog
{
    public DateTime Time { get; }
    public string Method { get; }
    public string Endpoint { get; }
    public int StatusCode { get; }
    public int DurationMs { get; }
    public string Message { get; }

    public MesApiCallLog(
        DateTime time,
        string method,
        string endpoint,
        int statusCode,
        int durationMs,
        string message)
    {
        Time = time;
        Method = method;
        Endpoint = endpoint;
        StatusCode = statusCode;
        DurationMs = durationMs;
        Message = message;
    }
}
