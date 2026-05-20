namespace SmartScada.Communication.Configuration;

public sealed class CommunicationTagOptions
{
    public string Name { get; init; } = string.Empty;
    public string DeviceId { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string? Topic { get; init; }
    public string? PayloadPath { get; init; }
    public string DataType { get; init; } = "Float64";
    public int ScanRateMs { get; init; } = 1000;
    public bool IsWritable { get; init; }
    public double Scale { get; init; } = 1.0;
    public double Offset { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public double? Deadband { get; init; }
}
