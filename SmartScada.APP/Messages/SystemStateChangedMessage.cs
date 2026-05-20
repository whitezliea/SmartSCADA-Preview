using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class SystemStateChangedMessage : ValueChangedMessage<string>
{
    public SystemStateChangedMessage(string state) : base(state)
    {
    }
}
