using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.CatalogMutationReceipts;

internal sealed class CatalogMutationReceiptRepository(CatalogDbContext context)
    : ICatalogMutationReceiptRepository
{
    public Task<CatalogMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        context.MutationReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken);

    public async Task<IReadOnlyList<CatalogMutationReceipt>> GetByKeysAsync(
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken = default)
    {
        if (keys.Count == 0)
        {
            return [];
        }

        return await context.MutationReceipts
            .AsNoTracking()
            .Where(x => keys.Contains(x.Key))
            .ToListAsync(cancellationToken);
    }

    public void Insert(CatalogMutationReceipt receipt) =>
        context.MutationReceipts.Add(receipt);
}
