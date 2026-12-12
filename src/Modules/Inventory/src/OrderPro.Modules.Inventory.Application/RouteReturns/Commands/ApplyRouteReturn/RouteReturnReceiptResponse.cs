namespace OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

public sealed record RouteReturnReceiptResponse(
    Guid Id,
    Guid RouteId,
    Guid ShipmentItemId,
    Guid ReservationId,
    Guid OriginalLotId,
    decimal SellableQuantity,
    decimal DamagedQuantity,
    bool Replayed);
