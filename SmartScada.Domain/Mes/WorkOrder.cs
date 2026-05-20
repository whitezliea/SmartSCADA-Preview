namespace SmartScada.Domain.Mes;

public sealed class WorkOrder
{
    public string WorkOrderNo { get; }
    public string ProductCode { get; }
    public string RecipeName { get; }
    public int TargetQuantity { get; }
    public int ProducedQuantity { get; private set; }
    public WorkOrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; }
    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public WorkOrder(
        string workOrderNo,
        string productCode,
        string recipeName,
        int targetQuantity)
    {
        WorkOrderNo = workOrderNo;
        ProductCode = productCode;
        RecipeName = recipeName;
        TargetQuantity = targetQuantity;
        ProducedQuantity = 0;
        Status = WorkOrderStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public void Start()
    {
        Status = WorkOrderStatus.InProgress;
        StartedAt = DateTime.UtcNow;
    }

    public void UpdateProgress(int quantity)
    {
        ProducedQuantity = quantity;

        if (ProducedQuantity >= TargetQuantity)
        {
            Status = WorkOrderStatus.Completed;
            CompletedAt = DateTime.UtcNow;
        }
    }
}
