namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public enum ImportRecordStatus
{
    Pending = 1,
    Processing = 2,
    Succeeded = 3,
    Failed = 4,
    Skipped = 5
}
