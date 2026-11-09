namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public interface IImportRecordRepository
{
    Task<ImportRecord?> GetAsync(long id, CancellationToken cancellationToken = default);
}
