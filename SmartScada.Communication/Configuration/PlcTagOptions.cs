namespace SmartScada.Communication.Configuration;

public sealed class PlcTagOptions
{
    public string Name { get; init; } = string.Empty;
    public string DeviceId { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string DataType { get; init; } = string.Empty;
    public int ScanRateMs { get; init; } = 500;
    public bool IsWritable { get; init; }
    public string ByteOrder { get; init; } = "Default";
    public ushort DataSize { get; init; }
    public double Scale { get; init; } = 1;
    public double Offset { get; init; }
}
