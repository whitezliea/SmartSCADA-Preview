using System.Text.Json;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;
using SmartScada.Domain.Tags;

namespace SmartScada.Communication.Mqtt;

public sealed class MqttPayloadParser
{
    public TagSample Parse(
        TagReadRequest tag,
        string payload,
        string deviceId)
    {
        var timestamp = DateTime.UtcNow;
        var quality = TagQuality.Good;
        object? value = payload;

        if (TryParseJsonPayload(payload, out var jsonValue, out var jsonQuality, out var jsonTimestamp))
        {
            value = jsonValue;
            quality = jsonQuality ?? TagQuality.Good;
            timestamp = jsonTimestamp ?? timestamp;
        }
        else
        {
            value = ConvertSimpleValue(payload, tag.DataType);
        }

        return new TagSample(
            tag.TagName,
            value,
            quality,
            timestamp,
            deviceId,
            ProtocolKind.Mqtt);
    }

    private static bool TryParseJsonPayload(
        string payload,
        out object? value,
        out TagQuality? quality,
        out DateTime? timestamp)
    {
        value = null;
        quality = null;
        timestamp = null;

        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            if (document.RootElement.TryGetProperty("value", out var valueElement))
                value = ReadJsonValue(valueElement);

            if (document.RootElement.TryGetProperty("quality", out var qualityElement) &&
                Enum.TryParse<TagQuality>(qualityElement.GetString(), ignoreCase: true, out var parsedQuality))
            {
                quality = parsedQuality;
            }

            if (document.RootElement.TryGetProperty("timestamp", out var timestampElement) &&
                DateTime.TryParse(timestampElement.GetString(), out var parsedTimestamp))
            {
                timestamp = parsedTimestamp.ToUniversalTime();
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static object? ReadJsonValue(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when element.TryGetInt32(out var intValue) => intValue,
            JsonValueKind.Number when element.TryGetDouble(out var doubleValue) => doubleValue,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };

    private static object? ConvertSimpleValue(string payload, TagDataType dataType) =>
        dataType switch
        {
            TagDataType.Bool when bool.TryParse(payload, out var boolValue) => boolValue,
            TagDataType.Int16 when short.TryParse(payload, out var int16Value) => int16Value,
            TagDataType.Int32 when int.TryParse(payload, out var int32Value) => int32Value,
            TagDataType.Float32 when float.TryParse(payload, out var floatValue) => floatValue,
            TagDataType.Float64 when double.TryParse(payload, out var doubleValue) => doubleValue,
            TagDataType.DateTime when DateTime.TryParse(payload, out var dateTimeValue) => dateTimeValue,
            _ => payload
        };
}
