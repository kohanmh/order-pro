using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StoreRepository(CustomersDbContext context) : IStoreRepository
{
    public async Task<Store?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Stores.FindAsync([id], cancellationToken);

    public void Insert(Store store) =>
        context.Stores.Add(store);
}