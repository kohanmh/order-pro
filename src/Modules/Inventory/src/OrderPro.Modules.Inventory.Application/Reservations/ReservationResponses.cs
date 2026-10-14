namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

public sealed record ReservationNamedRef(Guid Id, string Name);

public sealed record ReservationAdminResponse(
    Guid Id,
    Guid StockId,
    Guid OrderItemId,
    decimal Quantity,
    string Status,
    DateTime ExpiresAtUtc,
    ReservationNamedRef? Product = null,
    ReservationNamedRef? Warehouse = null);

public sealed record StockReservationResponse(
    Guid ReservationId,
    decimal Quantity,
    DateTime ExpiresAtUtc,
    bool IsReplay);
