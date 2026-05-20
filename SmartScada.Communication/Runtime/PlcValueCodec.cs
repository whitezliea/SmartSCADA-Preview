using SmartScada.Domain.Tags;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public static class PlcValueCodec
{
    public static object? ApplyEngineeringValue(PlcScanTagDefinition definition, object? rawValue)
    {
        if (rawValue is null)
            return null;

        if (definition.DataType is TagDataType.Float32 or TagDataType.Float64 or TagDataType.Int16 or TagDataType.Int32)
        {
            var number = Convert.ToDouble(rawValue);
            return number * definition.Scale + definition.Offset;
        }

        return rawValue;
    }

    public static object? ConvertForWrite(PlcScanTagDefinition definition, object? engineeringValue)
    {
        if (engineeringValue is null)
            return null;

        if (definition.DataType is TagDataType.Float32 or TagDataType.Float64 or TagDataType.Int16 or TagDataType.Int32)
        {
            var number = Convert.ToDouble(engineeringValue);
            var raw = definition.Scale == 0 ? number : (number - definition.Offset) / definition.Scale;

            return definition.DataType switch
            {
                TagDataType.Int16 => Convert.ToInt16(raw),
                TagDataType.Int32 => Convert.ToInt32(raw),
                TagDataType.Float32 => Convert.ToSingle(raw),
                TagDataType.Float64 => raw,
                _ => raw
            };
        }

        return engineeringValue;
    }
}
