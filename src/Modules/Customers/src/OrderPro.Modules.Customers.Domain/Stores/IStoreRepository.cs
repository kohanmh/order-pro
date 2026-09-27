using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Domain.Stores;

public sealed record StoreCustomerLink(Guid StoreId, Guid CustomerId);

public interface IStoreRepository
{
    Task<Store?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Store?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Store store);
    void InsertVendorBranch(StoreVendorBranch branch);
    Task<StoreVendorBranch?> GetVendorBranchAsync(
        Guid storeId,
        Guid id,
        CancellationToken cancellationToken = default);
    void RemoveVendorBranch(StoreVendorBranch branch);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsForCustomerAsync(Guid storeId, Guid customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StoreCustomerLink>> GetLinksAsync(
        IReadOnlyCollection<Guid> storeIds,
        CancellationToken cancellationToken = default);
    Task ReplaceMethodRestrictionsAsync(
        Guid storeId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default);
    Task<StoreCategoryMembership?> GetCategoryMembershipAsync(
        Guid storeId,
        Guid categoryId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);
    void AddCategoryMembership(StoreCategoryMembership membership);
    void RemoveCategoryMembership(StoreCategoryMembership membership);
}
