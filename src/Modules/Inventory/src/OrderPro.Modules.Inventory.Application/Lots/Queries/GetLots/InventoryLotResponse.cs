namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

public sealed record InventoryLotNamedRef(Guid Id, string Name);

public sealed record InventoryLotResponse(
    Guid Id,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal Quantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal UnitCost,
    string Status,
    string SupplierReference,
    string QuarantineReason,
    string RowVersion,
    InventoryLotNamedRef Product,
    InventoryLotNamedRef Warehouse);
