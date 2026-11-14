namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public interface IImportBatchRepository
{
    Task<ImportBatch?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ImportBatch?> GetHeaderAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ImportBatch?> GetBySourceBatchAsync(
        string sourceCode,
        string entityType,
        string sourceBatchId,
        CancellationToken cancellationToken = default);

    void Insert(ImportBatch batch);
}

