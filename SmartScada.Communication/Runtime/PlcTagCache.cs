using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public sealed class PlcTagCache
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, Tag> tagsByName;
    private readonly Dictionary<string, Tag> tagsById;
    private readonly Dictionary<string, PlcScanTagDefinition> definitionsByTagName;

    public PlcTagCache(IReadOnlyList<PlcScanTagDefinition> definitions)
    {
        tagsByName = new Dictionary<string, Tag>(StringComparer.OrdinalIgnoreCase);
        tagsById = new Dictionary<string, Tag>(StringComparer.OrdinalIgnoreCase);
        definitionsByTagName = definitions.ToDictionary(x => x.TagName, x => x, StringComparer.OrdinalIgnoreCase);

        foreach (var definition in definitions)
        {
            var tag = new Tag(
                CreateTagId(definition.TagName),
                definition.TagName,
                definition.TagName,
                definition.DataType,
                TagSource.PLC,
                new TagValue(GetDefaultValue(definition.DataType), DateTime.UtcNow),
                definition.IsWritable,
                alarmEnabled: false);

            tag.UpdateValue(tag.CurrentValue, TagQuality.Stale);
            tagsByName[tag.Name] = tag;
            tagsById[tag.Id.Value] = tag;
        }
    }

    public event Action<Tag>? TagChanged;

    public IReadOnlyList<Tag> GetAll()
    {
        lock (syncRoot)
            return tagsByName.Values.ToArray();
    }

    public Tag? GetById(TagId tagId)
    {
        lock (syncRoot)
            return tagsById.GetValueOrDefault(tagId.Value);
    }

    public Tag? GetByName(string tagName)
    {
        lock (syncRoot)
            return tagsByName.GetValueOrDefault(tagName);
    }

    public IReadOnlyList<Tag> GetBySource(TagSource source)
    {
        lock (syncRoot)
            return tagsByName.Values.Where(x => x.Source == source).ToArray();
    }

    public void Update(PlcScanTagDefinition definition, PlcReadResult result)
    {
        var quality = result.IsSuccess ? result.Quality : TagQuality.Bad;
        Update(definition.TagName, result.Value, quality, result.Timestamp);
    }

    public void Update(PlcScanTagDefinition definition, PlcWriteResult result)
    {
        var quality = result.IsSuccess ? result.Quality : TagQuality.Bad;
        Update(definition.TagName, result.WrittenValue, quality, result.Timestamp);
    }

    public void Update(TagSample sample)
    {
        Update(sample.TagName, sample.Value, sample.Quality, sample.Timestamp);
    }

    public void MarkDeviceTags(DeviceId deviceId, TagQuality quality)
    {
        List<Tag> changed = new();

        lock (syncRoot)
        {
            foreach (var tag in tagsByName.Values.Where(x =>
                         x.Source == TagSource.PLC &&
                         definitionsByTagName.TryGetValue(x.Name, out var definition) &&
                         definition.DeviceId.Equals(deviceId)))
            {
                tag.UpdateValue(new TagValue(tag.CurrentValue.Value, DateTime.UtcNow), quality);
                changed.Add(tag);
            }
        }

        foreach (var tag in changed)
            TagChanged?.Invoke(tag);
    }

    private void Update(string tagName, object? value, TagQuality quality, DateTime timestamp)
    {
        Tag? tag;
        var changed = false;

        lock (syncRoot)
        {
            if (!tagsByName.TryGetValue(tagName, out tag))
                return;

            changed = !Equals(tag.CurrentValue.Value, value) || tag.Quality != quality;
            tag.UpdateValue(new TagValue(value, timestamp), quality);
        }

        if (changed)
            TagChanged?.Invoke(tag);
    }

    private static TagId CreateTagId(string tagName)
    {
        var normalized = tagName
            .Replace(".", "-", StringComparison.Ordinal)
            .Replace("_", "-", StringComparison.Ordinal)
            .ToUpperInvariant();

        return new TagId($"TAG-{normalized}");
    }

    private static object? GetDefaultValue(TagDataType dataType) =>
        dataType switch
        {
            TagDataType.Bool => false,
            TagDataType.Int16 => (short)0,
            TagDataType.Int32 => 0,
            TagDataType.Float32 => 0f,
            TagDataType.Float64 => 0d,
            TagDataType.String => string.Empty,
            TagDataType.DateTime => DateTime.MinValue,
            _ => null
        };
}
