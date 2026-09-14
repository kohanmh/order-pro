using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICustomerAccessRepository
{
    Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
    Task GrantMembershipAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
    Task GrantStoreAccessAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetCustomerIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetStoreIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetStoreGrantIdsAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
    Task ReplaceAsync(
        Guid userId,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<StoreCustomerLink> stores,
        CancellationToken cancellationToken = default);
}
