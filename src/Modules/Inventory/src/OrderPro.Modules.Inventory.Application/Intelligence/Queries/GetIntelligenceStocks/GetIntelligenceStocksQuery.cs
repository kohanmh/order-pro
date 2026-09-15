using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;

public sealed record GetIntelligenceStocksQuery(Guid? WarehouseId, Guid? ProductId)
    : IQuery<IReadOnlyList<StockAdminResponse>>;
