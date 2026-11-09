using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportRecords;

internal sealed class ImportRecordRepository(DataImportDbContext context) : IImportRecordRepository
{
    public async Task<ImportRecord?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        await context.ImportRecords.FindAsync([id], cancellationToken);
}
