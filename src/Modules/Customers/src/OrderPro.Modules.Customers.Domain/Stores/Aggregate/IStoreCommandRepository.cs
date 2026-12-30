using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
namespace OrderPro.Modules.Customers.Domain.Stores;

public interface IStoreCommandRepository : IGenericCommandRepository<Store, Guid>
{
    Task<Store?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Store>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Store>> GetByCustomerCodePairsForUpdateAsync(
        IReadOnlyCollection<(Guid CustomerId, string Code)> pairs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<(Guid CustomerId, string Code), Guid>> GetCustomerCodeOwnersAsync(
        IReadOnlyCollection<(Guid CustomerId, string Code)> pairs,
        CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Store store, byte[] rowVersion);
    void InsertVendorBranch(StoreVendorBranch branch);

    Task<IReadOnlyList<StoreVendorBranch>> GetVendorBranchesByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoreVendorBranch>> GetVendorBranchesByPairsAsync(
        IReadOnlyCollection<(Guid StoreId, Guid VendorBranchId)> pairs,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsStoreVendorBranchAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default);

    Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<StoreVendorBranch?> GetVendorBranchAsync(
        Guid storeId,
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoreVendorBranch>> ListVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);
    // Compact current StoreId/VendorId uniqueness facts for transactional imports.
    Task<IReadOnlyList<(Guid StoreId, Guid VendorId)>> ListVendorKeysByStoreIdsAsync(
        IReadOnlyCollection<Guid> storeIds,
        CancellationToken cancellationToken = default);
    void RemoveVendorBranch(StoreVendorBranch branch);
    Task<bool> ExistsForCustomerAsync(Guid storeId, Guid customerId, CancellationToken cancellationToken = default);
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

    /// <summary>
    /// Replaces store categories via explicit EF remove/add (avoids RemoveAll + unique-index concurrency).
    /// </summary>
    void ReplaceCategories(Store store, IReadOnlyList<Guid> categoryIds);
}
