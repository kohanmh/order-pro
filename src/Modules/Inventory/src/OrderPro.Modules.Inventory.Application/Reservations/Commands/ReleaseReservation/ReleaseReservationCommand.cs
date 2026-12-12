using OrderPro.Modules.Inventory.Application.Stocks;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseReservation;

public sealed record ReleaseReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;
