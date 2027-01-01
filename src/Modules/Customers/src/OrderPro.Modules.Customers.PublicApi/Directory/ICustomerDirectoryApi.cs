using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerDirectoryApi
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
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<bool> IsVendorAssignedToStoreAsync(
        Guid storeId,
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Active nearby store ids only (no names/addresses/coordinates). For aggregate analytics.
    /// </summary>
    Task<IReadOnlyList<Guid>> FindNearbyActiveStoreIdsAsync(
        Guid originStoreId,
        double radiusKilometers,
        int maxCandidates,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, string>>> LookupCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, string>>> LookupStoreNamesAsync(
        IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> LookupStoreVendorBranchIdsAsync(
        Guid storeId, CancellationToken cancellationToken = default);

    // These operations require the authenticated caller of the current request.
    Task<IReadOnlyDictionary<Guid, string>> GetScopedCustomerNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyDictionary<Guid, string>> GetScopedStoreNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<Result<bool>> ValidateCampaignCategoriesAsync(IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<Result<IReadOnlyList<Guid>>> ResolveCampaignUsersAsync(IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyDictionary<Guid, string>> GetAuthorizedCustomerCategoryNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<DirectoryCustomer?> GetDirectoryCustomerAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<DirectoryPage<DirectoryCustomer>> ListDirectoryCustomersAsync(int page, int pageSize, string searchTerm, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyDictionary<Guid, string>> GetAuthorizedStoreCategoryNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<DirectoryStore?> GetDirectoryStoreAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<DirectoryPage<DirectoryStore>> ListDirectoryStoresAsync(int page, int pageSize, Guid? customerId, string searchTerm, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<IReadOnlyList<Guid>> SearchCustomerIdsAsync(string searchTerm, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);
    Task<IReadOnlyList<Guid>> SearchStoreIdsAsync(string searchTerm, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CustomerStoreVendorBranch>>(
            Error.Problem("Customers.StoreVendorBranchesUnavailable", "شعب فروشگاه در دسترس نیست.")));

    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedVendorIdsForStoreAsync(storeId, cancellationToken));

    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken));

    async Task<Result<IReadOnlyList<Guid>>> LookupAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        Result.Success(await GetAssignedStoreCategoryIdsAsync(storeId, cancellationToken));
}
