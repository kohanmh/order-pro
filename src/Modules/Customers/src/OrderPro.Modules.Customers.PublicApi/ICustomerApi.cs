namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomerApi
{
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

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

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
