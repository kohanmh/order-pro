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
}
