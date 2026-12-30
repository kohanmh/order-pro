using OrderPro.Modules.Inventory.Application.Warehouses.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

internal sealed class GetWarehousesQueryHandler(
    IWarehousesQueryRepository repository,
    IPricingVendorDirectoryApi pricingApi)
    : IQueryHandler<GetWarehousesQuery, PaginatedResult<WarehouseResponse>>
{
    public async Task<Result<PaginatedResult<WarehouseResponse>>> Handle(
        GetWarehousesQuery request,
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
            Search = search,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty]
        };

        int totalCount = await repository.GetWarehousesCountAsync(filter.Search, filter.HasBranchMatch, filter.BranchIds, cancellationToken);


        List<WarehouseListRow> rows = await repository.GetWarehousesRowsAsync(filter.Search, filter.HasBranchMatch, filter.BranchIds, (page - 1) * pageSize, pageSize, cancellationToken);

        Dictionary<Guid, PricingVendorBranchLookup> branches = await LoadBranchesAsync(rows, cancellationToken);
        List<WarehouseResponse> items = [.. rows.Select(row => Map(row, branches))];

        return new PaginatedResult<WarehouseResponse>(items, page, pageSize, totalCount);
    }

    private async Task<Dictionary<Guid, PricingVendorBranchLookup>> LoadBranchesAsync(
        IReadOnlyList<WarehouseListRow> rows,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds = rows
            .Select(row => row.VendorBranchId)
            .Where(id => id is Guid branchId && branchId != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        if (branchIds.Length == 0)
        {
            return [];
        }

        IReadOnlyList<PricingVendorBranchLookup> items =
            await pricingApi.LookupVendorBranchesAsync(branchIds, cancellationToken);

        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static WarehouseResponse Map(
        WarehouseListRow row,
        Dictionary<Guid, PricingVendorBranchLookup> branches)
    {
        Guid? branchId = row.VendorBranchId is Guid value && value != Guid.Empty ? value : null;
        if (branchId is not Guid resolved)
        {
            return new WarehouseResponse(row.Id, row.Name, row.Code, row.IsActive);
        }

        branches.TryGetValue(resolved, out PricingVendorBranchLookup? lookup);
        WarehouseNamedRef vendorBranch = new(resolved, lookup?.Name ?? string.Empty);
        WarehouseNamedRef? vendor = lookup is not null && lookup.VendorId != Guid.Empty
            ? new WarehouseNamedRef(lookup.VendorId, lookup.VendorName)
            : null;

        return new WarehouseResponse(row.Id, row.Name, row.Code, row.IsActive, vendorBranch, vendor);
    }

    internal sealed record WarehouseListRow(
        Guid Id,
        string Name,
        string Code,
        bool IsActive,
        Guid? VendorBranchId);
}
