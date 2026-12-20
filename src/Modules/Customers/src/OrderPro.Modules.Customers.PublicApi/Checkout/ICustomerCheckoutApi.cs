using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerCheckoutApi
{
    Task<Result<T>> WithActiveStoreAsync<T>(
        Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
        CancellationToken cancellationToken = default);

    Task<Result<CustomerCheckoutSnapshot>> GetCheckoutSnapshotAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);
}
