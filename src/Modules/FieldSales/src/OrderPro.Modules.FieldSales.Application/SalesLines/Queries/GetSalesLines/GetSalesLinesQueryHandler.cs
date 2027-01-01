using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

internal sealed class GetSalesLinesQueryHandler(ISalesLineQueryRepository queries, IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetSalesLinesQuery, PaginatedResult<SalesLineResponse>>
{
    public async Task<Result<PaginatedResult<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        IReadOnlyList<Guid> matchingBranchIds = search is null ? [] : await pricing.SearchVendorBranchIdsAsync(search, cancellationToken);
        (int totalCount, List<SalesLineMapper.SalesLineRow> rows) = await queries.GetSalesLinesAsync(page, pageSize, search, matchingBranchIds, request.VendorBranchId, request.IsActive, cancellationToken);
        var branches = (await pricing.LookupVendorBranchesAsync(rows.Where(row => row.VendorBranchId.HasValue)
            .Select(row => row.VendorBranchId!.Value).Distinct().ToArray(), cancellationToken)).ToDictionary(item => item.Id);
        return new PaginatedResult<SalesLineResponse>(
            rows.Select(row => SalesLineMapper.Map(row, row.VendorBranchId is Guid branchId && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch) ? branch : null)).ToList(),
            page,
            pageSize,
            totalCount);
    }
}
