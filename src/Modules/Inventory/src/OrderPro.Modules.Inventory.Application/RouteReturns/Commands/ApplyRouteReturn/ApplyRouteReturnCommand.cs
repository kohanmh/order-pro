namespace OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

public sealed record ApplyRouteReturnCommand(
    Guid ActorUserId,
    Guid RouteId,
    Guid ShipmentItemId,
    Guid ReservationId,
    string LotNumberSnapshot,
    decimal SellableQuantity,
    decimal DamagedQuantity,
    string IdempotencyKey) : ICommand<RouteReturnReceiptResponse>;
