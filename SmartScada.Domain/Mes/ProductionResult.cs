namespace SmartScada.Domain.Mes;

public sealed class ProductionResult
{
    public string WorkOrderNo { get; }
    public int PassQuantity { get; }
    public int FailQuantity { get; }
    public int TotalQuantity => PassQuantity + FailQuantity;
    public double Yield => TotalQuantity > 0 ? (double)PassQuantity / TotalQuantity * 100 : 0;
    public DateTime RecordedAt { get; }

    public ProductionResult(
        string workOrderNo,
        int passQuantity,
        int failQuantity,
        DateTime recordedAt)
    {
        WorkOrderNo = workOrderNo;
        PassQuantity = passQuantity;
        FailQuantity = failQuantity;
        RecordedAt = recordedAt;
    }
}
