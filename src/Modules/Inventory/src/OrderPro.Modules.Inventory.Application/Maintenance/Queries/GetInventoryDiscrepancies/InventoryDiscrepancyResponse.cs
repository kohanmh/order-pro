namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;

public sealed record InventoryDiscrepancyResponse(
    Guid? StockId,
    Guid ProductId,
    Guid WarehouseId,
    decimal? StockQuantity,
    decimal LotQuantity,
    decimal Difference,
    decimal? StockReserved,
    decimal LotReserved,
    decimal? StockQuarantined,
    decimal LotQuarantined,
    int ActiveExpiredLots,
    string? Reason);
