using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Intelligence.Queries;

internal interface IIntelligenceQueryRepository : IQueryRepository
{
    Task<List<GetStocksQueryHandler.StockRow>> GetIntelligenceStocksAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, string? search, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
}
