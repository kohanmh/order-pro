using OrderPro.Modules.Inventory.Application.Stocks;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitReservation;

public sealed record CommitReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;
