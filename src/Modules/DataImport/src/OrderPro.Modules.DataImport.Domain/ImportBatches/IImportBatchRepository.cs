namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public interface IImportBatchRepository
{
    Task<ImportBatch?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(ImportBatch batch);
}
