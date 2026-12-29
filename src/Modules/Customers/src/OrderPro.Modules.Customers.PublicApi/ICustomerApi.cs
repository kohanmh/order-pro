using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerApi
{
    /// <summary>
    /// Creates (or idempotently joins) the customer file and membership for a verified registration user.
    /// </summary>
    Task<Result> EnsureRegisteredCustomerAsync(
        Guid userId,
        string firstName,
        string lastName,
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(
            Error.Problem("Customers.RegistrationUnavailable", "Customer registration is not available.")));

    Task<bool> CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    Task<Result<T>> WithActiveStoreAsync<T>(
        Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<T>(
            Error.Conflict("Stores.CheckoutUnavailable", "Store status is unavailable.")));

    Task<ImportCustomersResponse> ImportCustomersAsync(
        ImportCustomersRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportStoresResponse> ImportStoresAsync(
        ImportStoresRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
        ImportStoreVendorBranchesRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Store vendor-branch assignments with owning vendor ids.
    /// Failure is distinct from an empty assignment list.
    /// </summary>
    Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CustomerStoreVendorBranch>>(
            Error.Problem("Customers.StoreVendorBranchesUnavailable", "شعب فروشگاه در دسترس نیست.")));

    /// <summary>
    /// Orderable vendor-branch ids for a customer/store after access checks.
    /// </summary>
    Task<Result<IReadOnlyList<Guid>>> GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
            Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

    /// <summary>
    /// Orderable branches with owning vendor ids (required for owner-scoped pricing).
    /// </summary>
    Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
            Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

    /// <summary>
    /// Confirms customer exists and, when store is set, that the store is accessible.
    /// </summary>
    Task<Result> EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId = default,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(
            Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

    Task<bool> IsVendorAssignedToStoreAsync(
        Guid storeId,
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<VendorBranchAccessRequestStatus?> GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    /// <summary>
    /// Same lookup as <see cref="GetAssignedVendorIdsForStoreAsync"/>, but a failed
    /// read stays a failure. Callers must not treat that failure as an empty assignment.
    /// </summary>
    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedVendorIdsForStoreAsync(storeId, cancellationToken));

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

    Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Failed category reads stay failures. An empty success means the customer
    /// or store truly has no assigned group.
    /// </summary>
    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken));

    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedStoreCategoryIdsAsync(storeId, cancellationToken));

    /// <summary>
    /// True when the user is a member of the customer (portal financial scope).
    /// </summary>
    Task<bool> CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    Task<IReadOnlyList<Guid>> SearchCustomerIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<Guid>> SearchStoreIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    /// <summary>
    /// Active nearby store ids only (no names/addresses/coordinates). For aggregate analytics.
    /// </summary>
    Task<IReadOnlyList<Guid>> FindNearbyActiveStoreIdsAsync(
        Guid originStoreId,
        double radiusKilometers,
        int maxCandidates,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default);

    Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new CustomerDiscountAudienceLookup(false, null));
}
