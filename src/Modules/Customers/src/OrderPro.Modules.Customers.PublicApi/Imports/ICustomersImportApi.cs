using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.PublicApi;

public interface ICustomersImportApi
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

    Task<Result<ImportCustomersResponse>> ApplyCustomersImportAsync(
        ImportCustomersRequest request, CancellationToken cancellationToken = default);

    Task<Result<ImportStoresResponse>> ApplyStoresImportAsync(
        ImportStoresRequest request, CancellationToken cancellationToken = default);

    Task<Result<ImportStoreVendorBranchesResponse>> ApplyStoreVendorBranchesImportAsync(
        ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default);
}
