using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportBatches;

internal sealed class ImportBatchRepository(DataImportDbContext context) : IImportBatchRepository
{
    public async Task<ImportBatch?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.ImportBatches
            .Include(x => x.Records)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<ImportBatch?> GetHeaderAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.ImportBatches.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<ImportBatch?> GetBySourceBatchAsync(
        string sourceCode,
        string entityType,
        string sourceBatchId,
        CancellationToken cancellationToken = default) =>
        await context.ImportBatches.FirstOrDefaultAsync(
            x => x.SourceCode == sourceCode
                 && x.EntityType == entityType
                 && x.SourceBatchId == sourceBatchId,
            cancellationToken);

    public void Insert(ImportBatch batch) => context.ImportBatches.Add(batch);
}
