using OrderPro.Modules.Inventory.Application.Stocks;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ExpireReservation;

public sealed record ExpireReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;
