namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

public sealed record StockNamedRef(Guid Id, string Name);

public sealed record StockProductRef(Guid Id, string Name, string Sku);

public sealed record StockAdminResponse(
    Guid Id,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    bool IsActive,
    string RowVersion,
    StockProductRef Product,
    StockNamedRef Warehouse);
