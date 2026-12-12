using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;

internal sealed class GetStockQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetStockQuery, StockAdminResponse>
{
    public async Task<Result<StockAdminResponse>> Handle(
        GetStockQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            {GetStocksQueryHandler.SelectSql}
            WHERE s.Id = @StockId;
            """;

        GetStocksQueryHandler.StockRow? row = await connection.QuerySingleOrDefaultAsync<GetStocksQueryHandler.StockRow>(new CommandDefinition(
            sql,
            new { request.StockId },
            cancellationToken: cancellationToken));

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
