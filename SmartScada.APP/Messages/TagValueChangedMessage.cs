using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class TagValueChangedMessage : ValueChangedMessage<string>
{
    public object? NewValue { get; }

    public TagValueChangedMessage(string tagName, object? newValue) : base(tagName)
    {
        NewValue = newValue;
    }
}
