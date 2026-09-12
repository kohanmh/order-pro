using OrderPro.Modules.Customers.Domain.StoreCategories;

namespace OrderPro.Modules.Customers.Domain.Stores;

public interface IStoreRepository
{
    Task<Store?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Store store);
}