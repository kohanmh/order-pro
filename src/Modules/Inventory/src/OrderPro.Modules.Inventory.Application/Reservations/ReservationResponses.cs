namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

public sealed record ReservationAdminResponse(
    Guid Id,
    Guid StockId,
    Guid OrderItemId,
    decimal Quantity,
    string Status,
    DateTime ExpiresAtUtc);

public sealed record StockReservationResponse(
    Guid ReservationId,
    decimal Quantity,
    DateTime ExpiresAtUtc,
    bool IsReplay);
