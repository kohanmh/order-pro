using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakeCustomerApi : ICustomerStoreAccessApi
{
    Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        Task.FromResult(false);

    Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

    Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
            Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

    Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure(
            Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

    Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken) =>
        Task.FromResult(false);

    Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken) =>
        Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

    Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public int AudienceCalls { get; private set; }

    public Task<bool> IsStoreAccessibleAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        AudienceCalls++;
        return Task.FromResult(new CustomerStorefrontAudienceLookup(
            CustomerStorefrontAudienceStatus.Accessible,
            new CustomerStorefrontAudience(customerId, storeId, [], [])));
    }
}
