using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Intelligence.Queries;

internal sealed class IntelligenceQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IIntelligenceQueryRepository
{
    public async Task<List<GetStocksQueryHandler.StockRow>> GetIntelligenceStocksAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, string? search, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            {InventoryStockReadSql.Select}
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
        return (await executor.QueryAsync<GetStocksQueryHandler.StockRow>(QueryConsistency.Eventual, "inventory.GetIntelligenceStocks", sql, new { WarehouseId = warehouseId, ProductId = productId, HasSearch = hasSearch, HasProductMatch = hasProductMatch, Search = search, ProductIds = productIds }, cancellationToken)).ToList();
    }
}
