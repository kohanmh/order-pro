using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerStoreAccessApi
{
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
}
