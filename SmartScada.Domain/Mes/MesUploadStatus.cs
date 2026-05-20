namespace SmartScada.Domain.Mes;

public enum MesUploadStatus
{
    Pending,
    Uploading,
    Success,
    Failed,
    Retrying,
    DeadLetter
}
