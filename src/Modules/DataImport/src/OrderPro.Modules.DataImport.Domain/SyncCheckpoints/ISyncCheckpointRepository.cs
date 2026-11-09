namespace OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

public interface ISyncCheckpointRepository
{
    Task<SyncCheckpoint?> GetAsync(
        string sourceCode,
        string entityType,
        CancellationToken cancellationToken = default);

    void Insert(SyncCheckpoint checkpoint);
}
