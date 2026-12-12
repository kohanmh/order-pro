namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;

public sealed record ReserveStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    Guid OrderItemId,
    decimal Quantity,
    DateTime ExpiresAtUtc,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<StockReservationResponse>;
