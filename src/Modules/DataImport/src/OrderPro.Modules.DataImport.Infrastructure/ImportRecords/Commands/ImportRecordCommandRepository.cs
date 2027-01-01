using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportRecords;

internal sealed class ImportRecordCommandRepository(CommandRepositoryContext<DataImportDbContext> context)
    : GenericCommandRepository<ImportRecord, long, DataImportDbContext>(context), IImportRecordCommandRepository
{
    public async Task<IReadOnlyList<ImportRecord>> GetReadyToApplyAsync(string entityType, int take, DateTime now, CancellationToken cancellationToken = default)
    {
        int pageSize = take <= 0 ? 100 : take;
        var selected = new List<ImportRecord>(pageSize);

        // Preserve the established queue priority and tracked rows for the command claim.
        selected.AddRange(await LoadOrderedWhereAsync(x => x.EntityType == entityType && x.Status == ImportRecordStatus.Pending,
            x => x.Id, pageSize, cancellationToken));
        int remaining = pageSize - selected.Count;

        if (remaining > 0)
        {
            selected.AddRange(await LoadOrderedWhereAsync(x => x.EntityType == entityType
                && x.Status == ImportRecordStatus.Failed && x.NextRetryAt != null && x.NextRetryAt <= now,
                x => x.Id, remaining, cancellationToken));
            remaining = pageSize - selected.Count;
        }

        if (remaining > 0)
        {
            selected.AddRange(await LoadOrderedWhereAsync(x => x.EntityType == entityType && x.Status == ImportRecordStatus.Processing,
                x => x.Id, remaining, cancellationToken));
        }

        return selected;
    }

    public Task<bool> HasOpenRecordsAsync(Guid batchId, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.BatchId == batchId && (x.Status == ImportRecordStatus.Pending
            || x.Status == ImportRecordStatus.Processing || x.Status == ImportRecordStatus.Failed && x.NextRetryAt != null), cancellationToken);
}
