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

    public void Insert(ImportBatch batch) => context.ImportBatches.Add(batch);
}
