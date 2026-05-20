namespace SmartScada.Communication.Abstractions;

public enum ProtocolKind
{
    Unknown = 0,
    ModbusTcp,
    Mqtt,
    SiemensS7,
    OpcUa,
    Serial
}
