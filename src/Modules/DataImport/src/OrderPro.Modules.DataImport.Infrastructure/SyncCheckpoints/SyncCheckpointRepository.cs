using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.SyncCheckpoints;

internal sealed class SyncCheckpointRepository(DataImportDbContext context) : ISyncCheckpointRepository
{
    public async Task<SyncCheckpoint?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        await context.SyncCheckpoints.FindAsync([id], cancellationToken);

    public async Task<SyncCheckpoint?> GetAsync(
        string sourceCode,
        string entityType,
        string publicationBatchId,
        CancellationToken cancellationToken = default) =>
        await context.SyncCheckpoints.FirstOrDefaultAsync(
            x => x.SourceCode == sourceCode
                 && x.EntityType == entityType
                 && x.PublicationBatchId == publicationBatchId,
            cancellationToken);

    public void Insert(SyncCheckpoint checkpoint) => context.SyncCheckpoints.Add(checkpoint);
}
