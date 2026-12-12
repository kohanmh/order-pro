namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

public sealed record StockMovementResponse(
    Guid Id,
    Guid StockId,
    Guid ProductId,
    Guid WarehouseId,
    string ProductName,
    string WarehouseName,
    decimal Quantity,
    string MovementType,
    string Direction,
    string IdempotencyKey,
    Guid CorrelationId,
    decimal BalanceAfter,
    DateTime CreatedAtUtc);
