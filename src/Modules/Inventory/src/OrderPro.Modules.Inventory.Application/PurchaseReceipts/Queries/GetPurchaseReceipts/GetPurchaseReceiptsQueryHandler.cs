using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;

internal sealed class GetPurchaseReceiptsQueryHandler(
    IPurchaseReceiptsQueryRepository repository,
    IPricingVendorDirectoryApi pricingApi)
    : IQueryHandler<GetPurchaseReceiptsQuery, PaginatedResult<PurchaseReceiptResponse>>
{
    public async Task<Result<PaginatedResult<PurchaseReceiptResponse>>> Handle(
        GetPurchaseReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedBranchIds = [];
        if (search is not null)
        {
            matchedBranchIds =
            [
                .. (await pricingApi.SearchVendorBranchIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasBranchMatch = matchedBranchIds.Length > 0;

        var filter = new
        {
            request.Status,
            request.WarehouseId,
            Search = search,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty]
        };


        int totalCount = await repository.GetPurchaseReceiptsCountAsync(filter.Status, filter.WarehouseId, filter.Search, filter.HasBranchMatch, filter.BranchIds, cancellationToken);


        List<PurchaseReceiptMapping.ReceiptRow> rows = await repository.GetPurchaseReceiptsRowsAsync(filter.Status, filter.WarehouseId, filter.Search, filter.HasBranchMatch, filter.BranchIds, (page - 1) * pageSize, pageSize, cancellationToken);

        Guid[] branchIds = [.. rows.Select(row => row.VendorBranchId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, string> branchNames = await LoadBranchNamesAsync(pricingApi, branchIds, cancellationToken);

        return new PaginatedResult<PurchaseReceiptResponse>(
            [.. rows.Select(row => PurchaseReceiptMapping.Map(row, replayed: false, branchNames))],
            page,
            pageSize,
            totalCount);
    }

    private static async Task<Dictionary<Guid, string>> LoadBranchNamesAsync(
        IPricingVendorDirectoryApi pricingApi,
        Guid[] branchIds,
        CancellationToken cancellationToken)
    {
        if (branchIds.Length == 0)
        {
            return [];
        }

        IReadOnlyList<PricingVendorBranchLookup> items =
            await pricingApi.LookupVendorBranchesAsync(branchIds, cancellationToken);

        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
    }
}
