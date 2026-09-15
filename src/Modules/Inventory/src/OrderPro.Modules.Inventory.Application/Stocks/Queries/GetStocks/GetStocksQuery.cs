using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

public sealed record GetStocksQuery(Guid? WarehouseId, Guid? ProductId) : IQuery<IReadOnlyList<StockAdminResponse>>;
