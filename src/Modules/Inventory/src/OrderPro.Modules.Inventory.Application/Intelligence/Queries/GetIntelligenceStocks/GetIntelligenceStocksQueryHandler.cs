using OrderPro.BuildingBlocks.Application.Pagination;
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
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        string sql =
            $"""
            {GetStocksQueryHandler.SelectSql}
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
              AND (
                    @HasSearch = 0
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.ProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.WarehouseId) LIKE N'%' + @Search + N'%'
                    OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasProductMatch = 1 AND s.ProductId IN @ProductIds)
                  )
            ORDER BY w.Name, s.ProductId;
            """;

        List<GetStocksQueryHandler.StockRow> rows =
            (await connection.QueryAsync<GetStocksQueryHandler.StockRow>(new CommandDefinition(sql, new
            {
                request.WarehouseId,
                request.ProductId,
                HasSearch = hasSearch ? 1 : 0,
                HasProductMatch = hasProductMatch ? 1 : 0,
                Search = search,
                ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
            }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await GetStocksQueryHandler.LoadProductsAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        return rows.Select(row => GetStocksQueryHandler.Map(row, products)).ToList();
    }
}
