namespace SmartScada.Application.Interfaces.Mes;

public sealed record MesUploadRequest(
    string TaskType,
    string WorkOrderNo,
    string BusinessKey,
    string PayloadJson);
