using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ExpireReservation;

internal sealed class ExpireReservationCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ExpireReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        ExpireReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "expire", true, cancellationToken);
}
