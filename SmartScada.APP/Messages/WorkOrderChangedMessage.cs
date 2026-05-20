using CommunityToolkit.Mvvm.Messaging.Messages;

namespace SmartScada.App.Messages;

public sealed class WorkOrderChangedMessage : ValueChangedMessage<string>
{
    public WorkOrderChangedMessage(string workOrderNo) : base(workOrderNo)
    {
    }
}
