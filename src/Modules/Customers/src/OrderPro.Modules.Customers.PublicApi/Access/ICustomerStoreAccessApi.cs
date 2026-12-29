using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerStoreAccessApi
{
    Task<bool> CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Orderable vendor-branch ids for a customer/store after access checks.
    /// </summary>
    Task<Result<IReadOnlyList<Guid>>> GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Orderable branches with owning vendor ids (required for owner-scoped pricing).
    /// </summary>
    Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirms customer exists and, when store is set, that the store is accessible.
    /// </summary>
    Task<Result> EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId = default,
        CancellationToken cancellationToken = default);

    Task<VendorBranchAccessRequestStatus?> GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<bool> IsStoreAccessibleAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the user is a member of the customer (portal financial scope).
    /// </summary>
    Task<bool> CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);

    /// <summary>Validates customer status and, when provided, store status and ownership for a system use case that owns its authorization.</summary>
    Task<Result<bool>> ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken = default);

    Task<Result<CustomerStorefrontAudience>> GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default);

    Task<Result<CustomerDiscountCategories>> GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default);

    Task<Result<VendorBranchAccessRequestStatus?>> LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken = default);

    // These operations require the authenticated caller of the current request.
    Task<bool> CanCurrentUserAccessStoreAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
