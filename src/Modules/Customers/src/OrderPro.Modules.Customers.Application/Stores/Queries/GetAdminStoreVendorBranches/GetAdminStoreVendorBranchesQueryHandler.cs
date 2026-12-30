using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

internal sealed class GetAdminStoreVendorBranchesQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient,
    IPricingVendorDirectoryApi pricingApi)
    : IQueryHandler<GetAdminStoreVendorBranchesQuery, PaginatedResult<AdminStoreVendorBranchResponse>>
{
    public async Task<Result<PaginatedResult<AdminStoreVendorBranchResponse>>> Handle(
        GetAdminStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedBranchIds = [];
        Guid[] matchedVendorIds = [];
        if (search is not null)
        {
            matchedBranchIds =
            [
                .. (await pricingApi.SearchVendorBranchIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];

            matchedVendorIds =
            [
                .. (await pricingApi.GetVendorsAsync(cancellationToken))
                    .Where(vendor =>
                        vendor.Id != Guid.Empty
                        && (vendor.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || vendor.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || vendor.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)))
                    .Select(vendor => vendor.Id)
                    .Distinct()
                    .Take(200)
            ];
        }

        (int totalCount, IReadOnlyList<StoreVendorBranchRow> rows) = await repository.GetAdminStoreVendorBranchPageAsync(request.StoreId, request.VendorId, search, matchedBranchIds, matchedVendorIds, page, pageSize, cancellationToken);

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        List<AdminStoreVendorBranchResponse> items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new AdminStoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.StoreName,
                    item.CustomerId,
                    item.CustomerName,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode);
            })
        ];

        return new PaginatedResult<AdminStoreVendorBranchResponse>(items, page, pageSize, totalCount);
    }
}
