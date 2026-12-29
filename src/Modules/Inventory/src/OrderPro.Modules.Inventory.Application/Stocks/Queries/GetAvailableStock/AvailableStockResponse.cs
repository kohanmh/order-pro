namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;

public sealed record AvailableStockResponse(
    Guid ProductId,
    Guid WarehouseId,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    bool Found = true);
