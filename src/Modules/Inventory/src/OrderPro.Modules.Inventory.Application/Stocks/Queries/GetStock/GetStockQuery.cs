using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;

public sealed record GetStockQuery(Guid StockId) : IQuery<StockAdminResponse>;
