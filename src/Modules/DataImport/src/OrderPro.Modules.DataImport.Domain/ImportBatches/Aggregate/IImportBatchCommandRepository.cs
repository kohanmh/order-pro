using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.ImportBatches;

public interface IImportBatchCommandRepository : IGenericCommandRepository<ImportBatch, Guid>
{
    Task<ImportBatch?> GetHeaderAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ImportBatch?> GetBySourceBatchAsync(string sourceCode, string entityType, string sourceBatchId, CancellationToken cancellationToken = default);
}
