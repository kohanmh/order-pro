namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal sealed record ReservationRow(
    Guid Id,
    Guid StockId,
    Guid OrderItemId,
    decimal Quantity,
    string Status,
    DateTime ExpiresAtUtc,
    Guid ProductId,
    Guid WarehouseId,
    string? WarehouseName);
