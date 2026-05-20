using SmartScada.Domain.Common;

namespace SmartScada.Domain.Tags;

public sealed class Tag : Entity<TagId>
{
    public string Name { get; private set; }
    public string DisplayName { get; private set; }
    public TagDataType DataType { get; private set; }
    public TagSource Source { get; private set; }
    public TagQuality Quality { get; private set; }
    public TagValue CurrentValue { get; private set; }
    public bool IsWritable { get; private set; }
    public bool AlarmEnabled { get; private set; }

    public Tag(
        TagId id,
        string name,
        string displayName,
        TagDataType dataType,
        TagSource source,
        TagValue currentValue,
        bool isWritable,
        bool alarmEnabled)
        : base(id)
    {
        Name = name;
        DisplayName = displayName;
        DataType = dataType;
        Source = source;
        CurrentValue = currentValue;
        IsWritable = isWritable;
        AlarmEnabled = alarmEnabled;
        Quality = TagQuality.Good;
    }

    public void UpdateValue(TagValue value, TagQuality quality)
    {
        CurrentValue = value;
        Quality = quality;
    }
}
