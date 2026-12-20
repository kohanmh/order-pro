namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICustomerAccessCommandRepository
{
    Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
    Task GrantMembershipAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
    Task GrantStoreAccessAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);
    Task<bool> RevokeMembershipAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> RevokeStoreAccessAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetStoreGrantIdsAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default);
}
