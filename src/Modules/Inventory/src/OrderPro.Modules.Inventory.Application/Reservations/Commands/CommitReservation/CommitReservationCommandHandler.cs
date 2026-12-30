using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitReservation;

internal sealed class CommitReservationCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CommitReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        CommitReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "commit", false, cancellationToken);
}
