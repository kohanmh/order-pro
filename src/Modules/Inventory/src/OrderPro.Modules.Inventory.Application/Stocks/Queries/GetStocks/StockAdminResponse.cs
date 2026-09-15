namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

public sealed record StockAdminResponse(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    bool IsActive,
    string RowVersion);
