using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class AlarmRaisedMessage : ValueChangedMessage<string>
{
    public AlarmRaisedMessage(string alarmId) : base(alarmId)
    {
    }
}
