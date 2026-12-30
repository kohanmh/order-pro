using OrderPro.Modules.Inventory.Application.CycleCounts.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;

internal sealed class GetCycleCountsQueryHandler(ICycleCountsQueryRepository repository)
    : IQueryHandler<GetCycleCountsQuery, PaginatedResult<CycleCountResponse>>
{
    public async Task<Result<PaginatedResult<CycleCountResponse>>> Handle(
        GetCycleCountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        var filter = new { request.Status, request.WarehouseId, Search = search };


        int totalCount = await repository.GetCycleCountsCountAsync(filter.Status, filter.WarehouseId, filter.Search, cancellationToken);


        List<CycleCountMapping.CountRow> rows = await repository.GetCycleCountsRowsAsync(filter.Status, filter.WarehouseId, filter.Search, (page - 1) * pageSize, pageSize, cancellationToken);

        return new PaginatedResult<CycleCountResponse>(
            [.. rows.Select(row => CycleCountMapping.Map(row))],
            page,
            pageSize,
            totalCount);
    }
}
