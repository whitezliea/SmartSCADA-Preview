using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class MesUploadStatusChangedMessage : ValueChangedMessage<string>
{
    public MesUploadStatusChangedMessage(string status) : base(status)
    {
    }
}
