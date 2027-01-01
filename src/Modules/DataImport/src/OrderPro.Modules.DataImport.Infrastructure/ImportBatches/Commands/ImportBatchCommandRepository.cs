using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportBatches;

internal sealed class ImportBatchCommandRepository(CommandRepositoryContext<DataImportDbContext> context)
    : GenericCommandRepository<ImportBatch, Guid, DataImportDbContext>(context), IImportBatchCommandRepository
{
    // Commands creating records need the tracked aggregate including its existing records.
    public override Task<ImportBatch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.Records, cancellationToken);

    public Task<ImportBatch?> GetHeaderAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ImportBatch>(x => x.Id == id, cancellationToken);

    public Task<ImportBatch?> GetBySourceBatchAsync(string sourceCode, string entityType, string sourceBatchId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ImportBatch>(x => x.SourceCode == sourceCode && x.EntityType == entityType && x.SourceBatchId == sourceBatchId, cancellationToken);
}
