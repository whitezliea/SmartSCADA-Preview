using SmartScada.Domain.Mes;

namespace SmartScada.Simulator.TestData;

public static class DemoMesSeed
{
    public static WorkOrder CreateCurrentWorkOrder()
    {
        var workOrder = new WorkOrder("WO-001", "Product-A", "Recipe-A", 1000);
        workOrder.Start();
        return workOrder;
    }

    public static IReadOnlyList<MesUploadTask> CreateInitialUploadTasks(string workOrderNo)
    {
        var production = new MesUploadTask("ProductionResult-001", workOrderNo);
        production.CompleteSuccess();

        var vision = new MesUploadTask("VisionResult-001", workOrderNo);
        vision.Fail("Mock MES returned 500");

        return new[]
        {
            production,
            vision,
            new MesUploadTask("AlarmEvent-001", workOrderNo)
        };
    }

    public static IReadOnlyList<MesApiCallLog> CreateInitialApiLogs()
    {
        return new[]
        {
            new MesApiCallLog(
                DateTime.UtcNow,
                "GET",
                "/workorders/current",
                200,
                Random.Shared.Next(30, 180),
                "OK"),
            new MesApiCallLog(
                DateTime.UtcNow,
                "POST",
                "/vision-results",
                500,
                Random.Shared.Next(30, 180),
                "Failed")
        };
    }
}
