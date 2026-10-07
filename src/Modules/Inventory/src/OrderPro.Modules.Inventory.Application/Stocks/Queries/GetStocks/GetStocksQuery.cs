using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

public sealed record GetStocksQuery(
    int Page,
    int PageSize,
    Guid? WarehouseId,
    Guid? ProductId,
    string SearchTerm = "") : IQuery<PaginatedResult<StockAdminResponse>>;
