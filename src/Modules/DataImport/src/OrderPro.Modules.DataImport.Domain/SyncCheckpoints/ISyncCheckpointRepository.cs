namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public interface ISyncCheckpointRepository
{
    Task<SyncCheckpoint?> GetAsync(long id, CancellationToken cancellationToken = default);

    Task<SyncCheckpoint?> GetAsync(
        string sourceCode,
        string entityType,
        string publicationBatchId,
        CancellationToken cancellationToken = default);

    void Insert(SyncCheckpoint checkpoint);
}
