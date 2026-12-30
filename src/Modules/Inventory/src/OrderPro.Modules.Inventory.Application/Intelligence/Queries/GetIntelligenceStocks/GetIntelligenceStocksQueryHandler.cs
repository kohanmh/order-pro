using OrderPro.Modules.Inventory.Application.Intelligence.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;

internal sealed class GetIntelligenceStocksQueryHandler(
    IIntelligenceQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetIntelligenceStocksQuery, IReadOnlyList<StockAdminResponse>>
{
    public async Task<Result<IReadOnlyList<StockAdminResponse>>> Handle(
        GetIntelligenceStocksQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);

        Guid[] matchedProductIds = [];
        if (term.Length > 0)
        {
            matchedProductIds = [.. (await catalog.SearchProductIdsAsync(term, includeInactive: true, cancellationToken))
                .Where(id => id != Guid.Empty)
                .Distinct()];
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;
        string? search = hasSearch ? term : null;


        List<GetStocksQueryHandler.StockRow> rows =
            await repository.GetIntelligenceStocksAsync(request.WarehouseId, request.ProductId, hasSearch ? 1 : 0, hasProductMatch ? 1 : 0, search, hasProductMatch ? matchedProductIds : [Guid.Empty], cancellationToken);

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await GetStocksQueryHandler.LoadProductsAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        return rows.Select(row => GetStocksQueryHandler.Map(row, products)).ToList();
    }
}
