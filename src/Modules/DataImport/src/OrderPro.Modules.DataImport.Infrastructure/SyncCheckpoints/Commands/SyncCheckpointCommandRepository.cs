using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.SyncCheckpoints;

internal sealed class SyncCheckpointCommandRepository(CommandRepositoryContext<DataImportDbContext> context)
    : GenericCommandRepository<SyncCheckpoint, long, DataImportDbContext>(context), ISyncCheckpointCommandRepository
{
    public Task<SyncCheckpoint?> GetByPublicationAsync(string sourceCode, string entityType, string publicationBatchId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<SyncCheckpoint>(x => x.SourceCode == sourceCode && x.EntityType == entityType && x.PublicationBatchId == publicationBatchId, cancellationToken);
}
