namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public enum ImportBatchStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    CompletedWithErrors = 4,
    Failed = 5
}
