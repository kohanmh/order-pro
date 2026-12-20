using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

internal sealed class GetAdminStoreVendorBranchesQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient)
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

        (int totalCount, IReadOnlyList<StoreVendorBranchSqlRow> rows) = await repository.GetAdminStoreVendorBranchPageAsync(request.StoreId, request.VendorId, term, page, pageSize, cancellationToken);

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
