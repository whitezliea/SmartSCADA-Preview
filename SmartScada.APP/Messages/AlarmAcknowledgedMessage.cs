using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class AlarmAcknowledgedMessage : ValueChangedMessage<string>
{
    public AlarmAcknowledgedMessage(string alarmId) : base(alarmId)
    {
    }
}
