using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public interface ISyncCheckpointCommandRepository : IGenericCommandRepository<SyncCheckpoint, long>
{
    Task<SyncCheckpoint?> GetByPublicationAsync(string sourceCode, string entityType, string publicationBatchId, CancellationToken cancellationToken = default);
}
