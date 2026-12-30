using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;

internal sealed class GetStockQueryHandler(
    IStocksQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetStockQuery, StockAdminResponse>
{
    public async Task<Result<StockAdminResponse>> Handle(
        GetStockQuery request,
        CancellationToken cancellationToken)
    {

        GetStocksQueryHandler.StockRow? row = await repository.GetStockAsync(request.StockId, cancellationToken);

        if (row is null)
        {
            return Result.Failure<StockAdminResponse>(StockErrors.NotFound(request.StockId));
        }

        IReadOnlyList<CatalogProductLookupItem> lookups =
            await catalog.LookupProductsAsync([row.ProductId], cancellationToken);

        CatalogProductLookupItem? product = lookups.FirstOrDefault(item => item.Id == row.ProductId);

        return GetStocksQueryHandler.Map(
            row,
            product?.Name ?? string.Empty,
            product?.Sku ?? string.Empty);
    }
}
