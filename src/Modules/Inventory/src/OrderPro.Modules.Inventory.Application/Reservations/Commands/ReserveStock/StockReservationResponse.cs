namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;

public sealed record StockReservationResponse(
    Guid ReservationId,
    decimal Quantity,
    DateTime ExpiresAtUtc,
    bool IsReplay);
