using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Domain.Receipts;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Catalog;

internal sealed class CatalogMutationReceiptRepository(CatalogDbContext context)
    : ICatalogMutationReceiptRepository
{
    public Task<CatalogMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        context.MutationReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken);

    public void Insert(CatalogMutationReceipt receipt) =>
        context.MutationReceipts.Add(receipt);
}
