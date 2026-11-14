using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportRecords;

internal sealed class ImportRecordRepository(DataImportDbContext context) : IImportRecordRepository
{
    public async Task<ImportRecord?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        await context.ImportRecords.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<ImportRecord>> GetReadyToApplyAsync(
        string entityType,
        int take,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        int pageSize = take <= 0 ? 100 : take;
        var selected = new List<ImportRecord>(pageSize);

        // 1) New work first — do not let early failures starve later pages.
        selected.AddRange(await context.ImportRecords
            .Where(x => x.EntityType == entityType && x.Status == ImportRecordStatus.Pending)
            .OrderBy(x => x.Id)
            .Take(pageSize)
            .ToListAsync(cancellationToken));

        int remaining = pageSize - selected.Count;
        if (remaining > 0)
        {
            // 2) Retries only after Pending queue is empty for this page.
            selected.AddRange(await context.ImportRecords
                .Where(x => x.EntityType == entityType
                    && x.Status == ImportRecordStatus.Failed
                    && x.NextRetryAt != null
                    && x.NextRetryAt <= now)
                .OrderBy(x => x.Id)
                .Take(remaining)
                .ToListAsync(cancellationToken));

            remaining = pageSize - selected.Count;
        }

        if (remaining > 0)
        {
            // 3) Recover abandoned Processing claims last (no extra attempt on reclaim).
            selected.AddRange(await context.ImportRecords
                .Where(x => x.EntityType == entityType && x.Status == ImportRecordStatus.Processing)
                .OrderBy(x => x.Id)
                .Take(remaining)
                .ToListAsync(cancellationToken));
        }

        return selected;
    }

    public async Task<bool> HasOpenRecordsAsync(Guid batchId, CancellationToken cancellationToken = default) =>
        await context.ImportRecords.AnyAsync(
            x => x.BatchId == batchId
                 && (x.Status == ImportRecordStatus.Pending
                     || x.Status == ImportRecordStatus.Processing
                     || x.Status == ImportRecordStatus.Failed && x.NextRetryAt != null),
            cancellationToken);
}
