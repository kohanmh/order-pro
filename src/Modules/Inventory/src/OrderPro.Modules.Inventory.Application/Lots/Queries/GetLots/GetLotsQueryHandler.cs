using OrderPro.Modules.Inventory.Application.Lots.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

internal sealed class GetLotsQueryHandler(
    ILotsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetLotsQuery, PaginatedResult<InventoryLotResponse>>
{
    public async Task<Result<PaginatedResult<InventoryLotResponse>>> Handle(
        GetLotsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, includeInactive: true, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;

        var filter = new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status,
            request.ExpiresFromUtc,
            request.ExpiresToUtc,
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };

        int totalCount = await repository.GetLotsCountAsync(filter.WarehouseId, filter.ProductId, filter.Status, filter.ExpiresFromUtc, filter.ExpiresToUtc, filter.Search, filter.HasProductMatch, filter.ProductIds, cancellationToken);


        List<InventoryLotMapping.LotRow> rows = await repository.GetLotsRowsAsync(filter.WarehouseId, filter.ProductId, filter.Status, filter.ExpiresFromUtc, filter.ExpiresToUtc, filter.Search, filter.HasProductMatch, filter.ProductIds, (page - 1) * pageSize, pageSize, cancellationToken);

        IReadOnlyDictionary<Guid, string> productNames = await InventoryLotMapping.LoadProductNamesAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        var items = rows.Select(row => InventoryLotMapping.Map(row, productNames)).ToList();
        return new PaginatedResult<InventoryLotResponse>(items, page, pageSize, totalCount);
    }
}
