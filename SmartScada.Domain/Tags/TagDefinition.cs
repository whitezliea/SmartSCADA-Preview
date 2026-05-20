namespace SmartScada.Domain.Tags;

public sealed class TagDefinition
{
    public string Name { get; }
    public string DisplayName { get; }
    public TagDataType DataType { get; }
    public TagSource Source { get; }
    public bool IsWritable { get; }
    public bool AlarmEnabled { get; }
    public string? Unit { get; }
    public string? Description { get; }

    public TagDefinition(
        string name,
        string displayName,
        TagDataType dataType,
        TagSource source,
        bool isWritable = false,
        bool alarmEnabled = false,
        string? unit = null,
        string? description = null)
    {
        Name = name;
        DisplayName = displayName;
        DataType = dataType;
        Source = source;
        IsWritable = isWritable;
        AlarmEnabled = alarmEnabled;
        Unit = unit;
        Description = description;
    }
}
