using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;

internal sealed class GetIntelligenceStocksQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetIntelligenceStocksQuery, IReadOnlyList<StockAdminResponse>>
{
    public async Task<Result<IReadOnlyList<StockAdminResponse>>> Handle(
        GetIntelligenceStocksQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            {GetStocksQueryHandler.SelectSql}
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
            ORDER BY w.Name, s.ProductId;
            """;

        List<GetStocksQueryHandler.StockRow> rows =
            (await connection.QueryAsync<GetStocksQueryHandler.StockRow>(new CommandDefinition(sql, new
            {
                request.WarehouseId,
                request.ProductId
            }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await GetStocksQueryHandler.LoadProductsAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        return rows.Select(row => GetStocksQueryHandler.Map(row, products)).ToList();
    }
}
