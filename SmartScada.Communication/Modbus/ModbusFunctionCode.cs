namespace SmartScada.Communication.Modbus;

internal static class ModbusFunctionCode
{
    public const byte ReadCoils = 1;
    public const byte ReadDiscreteInputs = 2;
    public const byte ReadHoldingRegisters = 3;
    public const byte ReadInputRegisters = 4;
    public const byte WriteSingleCoil = 5;
    public const byte WriteSingleRegister = 6;
    public const byte WriteMultipleRegisters = 16;
    public const byte ExceptionOffset = 0x80;
}
